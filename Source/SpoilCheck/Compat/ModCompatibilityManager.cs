using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using RimWorld;
using SpoilCheck.Api;
using SpoilCheck.Core;
using Verse;

namespace SpoilCheck.Compat
{
    public enum ModCompatStatus
    {
        Compatible = 0,
        DegradedUpdateSpoilCheck = 1,
        IncompatibleUpdateSpoilCheck = 2,
        IncompatibleContactModAuthor = 3,
        Faulted = 4
    }

    public enum ModCompatAction
    {
        None = 0,
        UpdateSpoilCheck = 1,
        ContactModAuthor = 2
    }

    public sealed class ModIntegrationCompatEntry
    {
        public string ModPackageId;
        public string ModName;
        public string BridgeVersion;
        public int ExpectedApiMajor;
        public int MinApiMinor;
        public int DetectedHostMajor;
        public int DetectedHostMinor;
        public ModCompatStatus Status;
        public string ReasonCode;
        public string DetailMessage;
        public string DetectionSource; // "handshake" | "legacy_scan" | "direct_ref"
        public bool IsSyntheticQA;

        public bool IsProblematic => Status != ModCompatStatus.Compatible;

        public ModCompatAction RecommendedAction => Status switch
        {
            ModCompatStatus.DegradedUpdateSpoilCheck => ModCompatAction.UpdateSpoilCheck,
            ModCompatStatus.IncompatibleUpdateSpoilCheck => ModCompatAction.UpdateSpoilCheck,
            ModCompatStatus.IncompatibleContactModAuthor => ModCompatAction.ContactModAuthor,
            ModCompatStatus.Faulted => ModCompatAction.ContactModAuthor,
            _ => ModCompatAction.None
        };

        /// <summary>
        /// Stable persistence key scoped to (mod packageId, bridge version, required API, installed Spoil Check API, reason).
        /// Updating either the mod's bridge or Spoil Check automatically produces a fresh key.
        /// Contains strictly technical metadata — NEVER secret IDs or content.
        /// </summary>
        public string WarningKey =>
            $"{SecretRegistry.NormalizePackageId(ModPackageId)}|bridge={BridgeVersion ?? "unknown"}|req={ExpectedApiMajor}.{MinApiMinor}|host={SpoilCheckApiV1.ApiMajorVersion}.{SpoilCheckApiV1.ApiMinorVersion}|code={ReasonCode ?? "UNKNOWN"}";
    }

    /// <summary>
    /// Tracks third-party Spoil Check integrations via:
    ///   1. Direct ABI-major-independent handshakes reported to SpoilCheckCompatEndpoint
    ///   2. Startup assembly scan for legacy v1.0 / v1.1 bridges that predate SpoilCheckCompatEndpoint
    ///
    /// Guarantees:
    /// - Supported older bridges (e.g. v1.0 / v1.1 on Spoil Check v1.2) are ALWAYS marked Compatible.
    /// - Never emits any warning when Spoil Check is absent or disabled (assembly not loaded).
    /// - Never exposes secret IDs, titles, hints, reveals, or option names in notifications or diagnostics.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class ModCompatibilityManager
    {
        public const string SpoilCheckModVersion = "1.1.2";

        private static readonly Dictionary<string, ModIntegrationCompatEntry> entriesByKey =
            new Dictionary<string, ModIntegrationCompatEntry>(StringComparer.OrdinalIgnoreCase);

        private static bool legacyScanDone;
        private static bool startupNotificationEvaluated;

        static ModCompatibilityManager()
        {
            LongEventHandler.ExecuteWhenFinished(() =>
            {
                EnsureLegacyScanCompleted();
                TryShowPendingCompatibilityNotification();
            });
        }

        public static void RecordReportedHandshake(
            string modPackageId,
            string modName,
            string bridgeVersion,
            int expectedApiMajor,
            int minApiMinor,
            int detectedHostMajor,
            int detectedHostMinor,
            int statusCode,
            string reasonCode,
            string detailMessage)
        {
            string normId = SecretRegistry.NormalizePackageId(modPackageId);
            if (string.IsNullOrEmpty(normId))
                normId = "unknown.mod";

            string displayName = !string.IsNullOrWhiteSpace(modName)
                ? modName.Trim()
                : SecretRegistry.ResolveModDisplayName(normId);

            ModCompatStatus parsedStatus = Enum.IsDefined(typeof(ModCompatStatus), statusCode)
                ? (ModCompatStatus)statusCode
                : ClassifyFromVersions(expectedApiMajor, minApiMinor, runtimeFaulted: false);

            var incoming = new ModIntegrationCompatEntry
            {
                ModPackageId = normId,
                ModName = displayName,
                BridgeVersion = string.IsNullOrWhiteSpace(bridgeVersion) ? "unknown" : bridgeVersion.Trim(),
                ExpectedApiMajor = expectedApiMajor,
                MinApiMinor = Math.Max(0, minApiMinor),
                DetectedHostMajor = detectedHostMajor > 0 ? detectedHostMajor : SpoilCheckApiV1.ApiMajorVersion,
                DetectedHostMinor = detectedHostMinor >= 0 ? detectedHostMinor : SpoilCheckApiV1.ApiMinorVersion,
                Status = parsedStatus,
                ReasonCode = string.IsNullOrWhiteSpace(reasonCode) ? "OK" : reasonCode.Trim(),
                DetailMessage = SanitizeDetail(detailMessage),
                DetectionSource = "handshake",
                IsSyntheticQA = false
            };

            // If an existing entry for the same mod already reported a higher severity (e.g. degraded v1.2 feature),
            // preserve the higher severity rather than downgrading it on a later Compatible handshake.
            if (entriesByKey.TryGetValue(normId, out var existing) && !existing.IsSyntheticQA)
            {
                if ((int)existing.Status > (int)incoming.Status && incoming.Status == ModCompatStatus.Compatible)
                    return;
            }

            entriesByKey[normId] = incoming;
        }

        public static void EnsureLegacyScanCompleted()
        {
            if (legacyScanDone)
                return;
            legacyScanDone = true;

            var runningMods = LoadedModManager.RunningModsListForReading;
            if (runningMods == null)
                return;

            var spoilCheckAsm = typeof(SpoilCheckMod).Assembly;
            string spoilCheckAsmName = spoilCheckAsm.GetName().Name;

            for (int i = 0; i < runningMods.Count; i++)
            {
                var mod = runningMods[i];
                if (mod == null || mod.IsCoreMod)
                    continue;

                string normPkg = SecretRegistry.NormalizePackageId(mod.PackageIdPlayerFacing ?? mod.PackageId);
                if (string.Equals(normPkg, "laurient.spoilcheck", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(normPkg, "spoilcheck.mod", StringComparison.OrdinalIgnoreCase))
                    continue;

                // Already self-reported via SpoilCheckCompatEndpoint -> authoritative
                if (entriesByKey.ContainsKey(normPkg))
                    continue;

                var loadedAsms = mod.assemblies?.loadedAssemblies;
                if (loadedAsms == null || loadedAsms.Count == 0)
                    continue;

                for (int j = 0; j < loadedAsms.Count; j++)
                {
                    var asm = loadedAsms[j];
                    if (asm == null || asm == spoilCheckAsm)
                        continue;

                    Type bridgeType = FindLegacyBridgeType(asm);
                    if (bridgeType != null)
                    {
                        var entry = InspectLegacyBridgeType(normPkg, mod.Name, bridgeType);
                        if (entry != null)
                        {
                            entriesByKey[normPkg] = entry;
                            break;
                        }
                    }

                    // Fallback: detect direct compile-time reference to SpoilCheck.dll (typed SpoilCheckApiV1 consumers)
                    if (ReferencesAssembly(asm, spoilCheckAsmName))
                    {
                        entriesByKey[normPkg] = new ModIntegrationCompatEntry
                        {
                            ModPackageId = normPkg,
                            ModName = string.IsNullOrWhiteSpace(mod.Name) ? normPkg : mod.Name,
                            BridgeVersion = "direct-api",
                            ExpectedApiMajor = SpoilCheckApiV1.ApiMajorVersion,
                            MinApiMinor = 0,
                            DetectedHostMajor = SpoilCheckApiV1.ApiMajorVersion,
                            DetectedHostMinor = SpoilCheckApiV1.ApiMinorVersion,
                            Status = ModCompatStatus.Compatible,
                            ReasonCode = "OK_DIRECT_REF",
                            DetailMessage = string.Empty,
                            DetectionSource = "direct_ref"
                        };
                        break;
                    }
                }
            }
        }

        public static List<ModIntegrationCompatEntry> GetAllEntriesSorted()
        {
            EnsureLegacyScanCompleted();
            return entriesByKey.Values
                .OrderByDescending(e => e.IsProblematic)
                .ThenByDescending(e => (int)e.Status)
                .ThenBy(e => e.ModName ?? e.ModPackageId, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        public static List<ModIntegrationCompatEntry> GetUnseenProblematicEntries()
        {
            EnsureLegacyScanCompleted();
            var dismissed = SpoilCheckMod.Settings?.DismissedCompatWarningKeys;
            var unseen = new List<ModIntegrationCompatEntry>();
            foreach (var entry in GetAllEntriesSorted())
            {
                if (!entry.IsProblematic)
                    continue;
                if (dismissed != null && dismissed.Contains(entry.WarningKey))
                    continue;
                unseen.Add(entry);
            }
            return unseen;
        }

        public static void AcknowledgeWarnings(IEnumerable<ModIntegrationCompatEntry> entries, bool persistSettings = true)
        {
            var settings = SpoilCheckMod.Settings;
            if (settings == null || entries == null)
                return;

            settings.DismissedCompatWarningKeys ??= new List<string>();
            bool changed = false;
            foreach (var entry in entries)
            {
                if (entry == null || !entry.IsProblematic)
                    continue;
                string key = entry.WarningKey;
                if (!settings.DismissedCompatWarningKeys.Contains(key))
                {
                    settings.DismissedCompatWarningKeys.Add(key);
                    changed = true;
                }
            }

            if (changed && persistSettings)
            {
                LoadedModManager.GetMod<SpoilCheckMod>()?.WriteSettings();
            }
        }

        public static void ResetDismissedWarnings(bool persistSettings = true)
        {
            var settings = SpoilCheckMod.Settings;
            if (settings == null)
                return;
            settings.DismissedCompatWarningKeys ??= new List<string>();
            settings.DismissedCompatWarningKeys.Clear();
            if (persistSettings)
                LoadedModManager.GetMod<SpoilCheckMod>()?.WriteSettings();
        }

        public static void TryShowPendingCompatibilityNotification()
        {
            if (startupNotificationEvaluated)
                return;
            if (Find.WindowStack == null)
                return;

            var unseen = GetUnseenProblematicEntries();
            startupNotificationEvaluated = true;
            if (unseen.Count == 0)
                return;

            if (!Find.WindowStack.IsOpen<Dialog_SpoilCheckCompatibility>())
            {
                Find.WindowStack.Add(new Dialog_SpoilCheckCompatibility(unseen));
            }
        }

        public static string BuildSanitizedDiagnosticReport()
        {
            EnsureLegacyScanCompleted();
            var entries = GetAllEntriesSorted();
            var sb = new StringBuilder();
            sb.AppendLine("=== Spoil Check Mod Compatibility Diagnostic ===");
            sb.AppendLine($"Spoil Check: Laurient.SpoilCheck v{SpoilCheckModVersion} (ABI v{SpoilCheckApiV1.ApiMajorVersion}.{SpoilCheckApiV1.ApiMinorVersion})");
            sb.AppendLine($"RimWorld: {VersionControl.CurrentVersionStringWithRev}");
            sb.AppendLine($"Detected integrations: {entries.Count} (incompatible/degraded: {entries.Count(e => e.IsProblematic)})");
            sb.AppendLine();

            if (entries.Count == 0)
            {
                sb.AppendLine("(No third-party Spoil Check integrations detected.)");
            }
            else
            {
                foreach (var e in entries)
                {
                    sb.AppendLine($"- {e.ModName} ({e.ModPackageId})");
                    sb.AppendLine($"  Bridge: {e.BridgeVersion} | Required API: v{e.ExpectedApiMajor}.{e.MinApiMinor}+ | Source: {e.DetectionSource}");
                    sb.AppendLine($"  Status: {e.Status} ({e.ReasonCode}) | Action: {e.RecommendedAction}");
                    if (!string.IsNullOrEmpty(e.DetailMessage))
                        sb.AppendLine($"  Detail: {e.DetailMessage}");
                }
            }

            return sb.ToString().TrimEnd();
        }

        // --- QA & unit verification helpers ---
        internal static ModIntegrationCompatEntry InspectLegacyBridgeTypeForQA(string packageId, string modName, Type bridgeType)
        {
            return InspectLegacyBridgeType(SecretRegistry.NormalizePackageId(packageId), modName, bridgeType);
        }

        internal static void RegisterSyntheticEntryForQA(ModIntegrationCompatEntry entry)
        {
            if (entry == null || string.IsNullOrEmpty(entry.ModPackageId))
                return;
            entry.ModPackageId = SecretRegistry.NormalizePackageId(entry.ModPackageId);
            entry.IsSyntheticQA = true;
            entriesByKey[entry.ModPackageId] = entry;
        }

        internal static void ClearSyntheticEntriesForQA()
        {
            var keys = entriesByKey.Where(kv => kv.Value.IsSyntheticQA).Select(kv => kv.Key).ToList();
            for (int i = 0; i < keys.Count; i++)
                entriesByKey.Remove(keys[i]);
        }

        private static Type FindLegacyBridgeType(Assembly asm)
        {
            var direct = asm.GetType("SpoilCheck.Bridge.SpoilCheckBridge", throwOnError: false);
            if (direct != null)
                return direct;

            try
            {
                var types = asm.GetTypes();
                for (int i = 0; i < types.Length; i++)
                {
                    var t = types[i];
                    if (t == null || !t.IsClass)
                        continue;
                    if (t.GetField("ExpectedAbiMajorVersion", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static) != null &&
                        t.GetField("MinAbiMinorVersion", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static) != null)
                    {
                        return t;
                    }
                }
            }
            catch
            {
                // Ignore ReflectionTypeLoadException on unrelated assemblies
            }
            return null;
        }

        private static bool ReferencesAssembly(Assembly asm, string targetName)
        {
            try
            {
                var refs = asm.GetReferencedAssemblies();
                for (int i = 0; i < refs.Length; i++)
                {
                    if (string.Equals(refs[i].Name, targetName, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
            catch
            {
                // Ignore
            }
            return false;
        }

        private static ModIntegrationCompatEntry InspectLegacyBridgeType(string normPkg, string modName, Type bridgeType)
        {
            try
            {
                int expectedMajor = ReadIntConstOrField(bridgeType, "ExpectedAbiMajorVersion", 1);
                int minMinor = ReadIntConstOrField(bridgeType, "MinAbiMinorVersion", 0);
                string bridgeVer = ReadStringConstOrField(bridgeType, "BridgeVersion", null);

                if (string.IsNullOrEmpty(bridgeVer))
                {
                    bool hasV12 = bridgeType.GetMethod("ConfigureOptionMetadata", BindingFlags.Public | BindingFlags.Static) != null;
                    bool hasV11 = bridgeType.GetMethod("RegisterPhotoVisualDrawer", BindingFlags.Public | BindingFlags.Static) != null;
                    bridgeVer = hasV12 ? "1.2.x (legacy-scan)" : hasV11 ? "1.1.x (legacy)" : "1.0.x (legacy)";
                }

                // Read current BridgeStatus enum value if present (0=NotYetBound, 1=Active, 2=NotInstalled, 3=NotYetInitialized, 4=IncompatibleVersion, 5=Faulted)
                int rawStatus = 0;
                var fStatus = bridgeType.GetField("status", BindingFlags.NonPublic | BindingFlags.Static);
                if (fStatus != null)
                {
                    object val = fStatus.GetValue(null);
                    if (val != null)
                        rawStatus = Convert.ToInt32(val);
                }

                bool runtimeFaulted = rawStatus == 5;
                var compatStatus = ClassifyFromVersions(expectedMajor, minMinor, runtimeFaulted);
                string reason = compatStatus switch
                {
                    ModCompatStatus.Compatible => "OK_LEGACY_SUPPORTED",
                    ModCompatStatus.IncompatibleUpdateSpoilCheck => expectedMajor > SpoilCheckApiV1.ApiMajorVersion ? "HOST_TOO_OLD_MAJOR" : "HOST_TOO_OLD_MINOR",
                    ModCompatStatus.IncompatibleContactModAuthor => "HOST_TOO_NEW_MAJOR",
                    ModCompatStatus.Faulted => "BIND_FAULT",
                    _ => "UNKNOWN"
                };

                string detail = compatStatus switch
                {
                    ModCompatStatus.IncompatibleUpdateSpoilCheck =>
                        $"Mod bridge expects Spoil Check API v{expectedMajor}.{minMinor}+, but installed Spoil Check provides API v{SpoilCheckApiV1.ApiMajorVersion}.{SpoilCheckApiV1.ApiMinorVersion}.",
                    ModCompatStatus.IncompatibleContactModAuthor =>
                        $"Mod bridge targets obsolete Spoil Check API v{expectedMajor}.x, which is no longer supported by API v{SpoilCheckApiV1.ApiMajorVersion}.{SpoilCheckApiV1.ApiMinorVersion}.",
                    ModCompatStatus.Faulted =>
                        "Mod bridge encountered a runtime fault during reflection binding.",
                    _ => string.Empty
                };

                return new ModIntegrationCompatEntry
                {
                    ModPackageId = normPkg,
                    ModName = string.IsNullOrWhiteSpace(modName) ? normPkg : modName,
                    BridgeVersion = bridgeVer,
                    ExpectedApiMajor = expectedMajor,
                    MinApiMinor = Math.Max(0, minMinor),
                    DetectedHostMajor = SpoilCheckApiV1.ApiMajorVersion,
                    DetectedHostMinor = SpoilCheckApiV1.ApiMinorVersion,
                    Status = compatStatus,
                    ReasonCode = reason,
                    DetailMessage = detail,
                    DetectionSource = "legacy_scan"
                };
            }
            catch
            {
                return null;
            }
        }

        public static ModCompatStatus ClassifyFromVersions(int expectedMajor, int minMinor, bool runtimeFaulted)
        {
            if (runtimeFaulted)
                return ModCompatStatus.Faulted;

            int hostMajor = SpoilCheckApiV1.ApiMajorVersion;
            int hostMinor = SpoilCheckApiV1.ApiMinorVersion;

            if (expectedMajor > hostMajor)
                return ModCompatStatus.IncompatibleUpdateSpoilCheck;
            if (expectedMajor < hostMajor)
                return ModCompatStatus.IncompatibleContactModAuthor;
            if (minMinor > hostMinor)
                return ModCompatStatus.IncompatibleUpdateSpoilCheck;

            // Supported older bridge (e.g. v1.0 / v1.1 on v1.2 host) is ALWAYS Compatible!
            return ModCompatStatus.Compatible;
        }

        private static int ReadIntConstOrField(Type t, string name, int fallback)
        {
            var f = t.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            if (f == null) return fallback;
            try { return Convert.ToInt32(f.GetValue(null)); }
            catch { return fallback; }
        }

        private static string ReadStringConstOrField(Type t, string name, string fallback)
        {
            var f = t.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            if (f == null) return fallback;
            try { return f.GetValue(null) as string ?? fallback; }
            catch { return fallback; }
        }

        private static string SanitizeDetail(string detail)
        {
            if (string.IsNullOrWhiteSpace(detail))
                return string.Empty;
            string clean = detail.Trim();
            return clean.Length > 320 ? clean.Substring(0, 320) + "..." : clean;
        }
    }
}
