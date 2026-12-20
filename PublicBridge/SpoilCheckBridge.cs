// ============================================================================
// SpoilCheckBridge.cs — Public Zero-Reference Integration Bridge (ABI v1.0 / v1.1 / v1.2)
// Drop this single file into any RimWorld 1.7 mod (no reference to SpoilCheck.dll).
// Safe when Spoil Check is absent, older/newer incompatible major version,
// not yet initialized, or encountering runtime faults.
// ============================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Verse;

namespace SpoilCheck.Bridge
{
    public enum BridgeStatus
    {
        NotYetBound = 0,
        Active = 1,
        NotInstalled = 2,
        NotYetInitialized = 3,
        IncompatibleVersion = 4,
        Faulted = 5
    }

    public enum BridgeSecretCategory
    {
        Discovery = 0,
        Exploit = 1,
        Interaction = 2
    }

    public enum BridgeObservationLevel
    {
        Panoramic = 0,
        Normal = 1,
        Close = 2,
        Attentive = 3,
        Inspection = 4
    }

    [Flags]
    public enum BridgeObservationFlags
    {
        None = 0,
        Systematic = 1 << 0,
        UnfoggedZone = 1 << 1,
        ColonistInvolved = 1 << 2,
        ColonyWitness = 1 << 3,
        DirectObservation = 1 << 4,
        Inspection = 1 << 5,
        CustomPredicate = 1 << 6
    }

    public enum BridgeConditionCombineMode
    {
        AllOf = 0,
        AnyOf = 1
    }

    public enum BridgeSecretState
    {
        Hidden = 0,
        HintObtained = 1,
        Discovered = 2,
        Spoiled = 3,
        SpoiledAndEncountered = 4
    }

    public enum BridgeFloatDisplayMode
    {
        Raw = 0,
        PercentRatio = 1,
        PercentDirect = 2,
        Multiplier = 3
    }

    /// <summary>
    /// Value-type formatting specification for the v1.2 DrawFloatSecretOption overload.
    /// Using a struct guarantees zero CS0121 overload ambiguity with v1.0/v1.1 positional,
    /// optional, named, or null string arguments.
    /// </summary>
    public struct BridgeFloatOptionFormat
    {
        public float Step;
        public BridgeFloatDisplayMode DisplayMode;
        public string Format;
        public string Suffix;
        public string FallbackTooltip;
    }

    /// <summary>
    /// Value-type formatting specification for the v1.2 DrawIntSecretOption overload.
    /// Using a struct guarantees zero CS0121 overload ambiguity with v1.0/v1.1 calls.
    /// </summary>
    public struct BridgeIntOptionFormat
    {
        public int Step;
        public string Suffix;
        public string FallbackTooltip;
    }

    public sealed class BridgeSecretRegistration
    {
        public string Id;
        public BridgeSecretCategory Category = BridgeSecretCategory.Discovery;
        public string OwnerModPackageId;
        public string OwnerModName;
        public string[] RelatedModPackageIds;
        public string[] RequiredModPackageIds;
        // Additive v1.2: OR-required mod dependencies (if non-empty, at least one must be active)
        public string[] AnyRequiredModPackageIds;
        public string TitleKey;
        public string HintKey;
        public string RevealKey;
        public string FallbackTitle;
        public string FallbackHint;
        public string FallbackReveal;
        // Additive v1.2: explicit mandatory AND prerequisites evaluated prior to ObservationFlags
        public BridgeObservationFlags PrerequisiteFlags = BridgeObservationFlags.None;
        public BridgeObservationFlags ObservationFlags = BridgeObservationFlags.UnfoggedZone | BridgeObservationFlags.DirectObservation;
        public BridgeConditionCombineMode CombineMode = BridgeConditionCombineMode.AllOf;
        public BridgeObservationLevel ObservationLevel = BridgeObservationLevel.Normal;
        public float AttentiveDurationSeconds = 1.5f;
        public bool AttentiveCumulative = false;
        public bool ObservableAfterAction;
        public bool AllowMissedOpportunityLetter = true;
        public string[] LinkedOptionIds;
    }

    public sealed class BridgeOptionRegistration
    {
        public string OptionId;
        public string ModPackageId;
        public string LabelKey;
        public string TooltipKey;
        public string FallbackLabel;
        public string FallbackTooltip;
        public int ValueTypeCode; // 0=bool, 1=int, 2=float, 3=string
        public string SerializedDefault;
        public string[] RequiredSecretIds;
        // Additive v1.2 optional range, step & display mode metadata
        public bool HasRange;
        public float MinValue;
        public float MaxValue;
        public float Step;
        public BridgeFloatDisplayMode DisplayMode = BridgeFloatDisplayMode.Raw;

        public static BridgeOptionRegistration Bool(string optionId, string modPackageId, string labelKey, string tooltipKey, bool defaultValue, params string[] requiredSecretIds) =>
            new BridgeOptionRegistration
            {
                OptionId = optionId,
                ModPackageId = modPackageId,
                LabelKey = labelKey,
                TooltipKey = tooltipKey,
                ValueTypeCode = 0,
                SerializedDefault = defaultValue ? "true" : "false",
                RequiredSecretIds = requiredSecretIds
            };

        public static BridgeOptionRegistration Int(string optionId, string modPackageId, string labelKey, string tooltipKey, int defaultValue, params string[] requiredSecretIds) =>
            new BridgeOptionRegistration
            {
                OptionId = optionId,
                ModPackageId = modPackageId,
                LabelKey = labelKey,
                TooltipKey = tooltipKey,
                ValueTypeCode = 1,
                SerializedDefault = defaultValue.ToString(CultureInfo.InvariantCulture),
                RequiredSecretIds = requiredSecretIds
            };

        public static BridgeOptionRegistration Float(string optionId, string modPackageId, string labelKey, string tooltipKey, float defaultValue, params string[] requiredSecretIds) =>
            new BridgeOptionRegistration
            {
                OptionId = optionId,
                ModPackageId = modPackageId,
                LabelKey = labelKey,
                TooltipKey = tooltipKey,
                ValueTypeCode = 2,
                SerializedDefault = defaultValue.ToString("R", CultureInfo.InvariantCulture),
                RequiredSecretIds = requiredSecretIds
            };
    }

    public sealed class BridgeOpportunityContext
    {
        public Map Map;
        public IntVec3 FocusCell = IntVec3.Invalid;
        public List<Thing> Subjects;
        public float FramingRadiusCells = 4.5f;
        public Func<bool> CustomPredicate;
        public bool HideLocationInLetter;
    }

    public static class SpoilCheckBridge
    {
        public const string BridgeVersion = "1.2.0";
        public const int ExpectedAbiMajorVersion = 1;
        public const int MinAbiMinorVersion = 0;

        private static BridgeStatus status = BridgeStatus.NotYetBound;
        private static bool flushScheduled;
        private static bool notInstalledRecheckDone;
        private static bool loggedIncompatible;
        private static Type cachedAbiType;
        private static Assembly cachedSpoilCheckAssembly;
        private static int detectedHostMajor;
        private static int detectedHostMinor;
        private static int skippedV12SecretCount;
        private static string cachedOwnerModPackageId;
        private static string cachedOwnerModName;

        // Diagnostic counter to verify zero repeated AppDomain assembly scans when Spoil Check is absent
        public static int AssemblyScanCount { get; private set; }

        private static readonly List<BridgeSecretRegistration> queuedSecrets = new List<BridgeSecretRegistration>();
        private static readonly List<BridgeOptionRegistration> queuedOptions = new List<BridgeOptionRegistration>();
        private static readonly List<Action> queuedOptionListeners = new List<Action>();
        private static readonly List<Action> queuedReadyListeners = new List<Action>();
        private static readonly List<KeyValuePair<string, bool>> queuedAttentiveModes = new List<KeyValuePair<string, bool>>();
        private static readonly List<KeyValuePair<string, string[]>> queuedAnyRequiredMods = new List<KeyValuePair<string, string[]>>();
        private static readonly List<KeyValuePair<string, BridgeObservationFlags>> queuedPrerequisiteFlags = new List<KeyValuePair<string, BridgeObservationFlags>>();
        private static readonly List<KeyValuePair<string, Action<Map, CellRect>>> queuedVisualDrawers = new List<KeyValuePair<string, Action<Map, CellRect>>>();
        private static readonly List<QueuedOptionMetadata> queuedOptionMetadata = new List<QueuedOptionMetadata>();
        private static readonly HashSet<string> warnedUnsupportedV12Secrets = new HashSet<string>(StringComparer.Ordinal);

        private sealed class QueuedOptionMetadata
        {
            public string OptionId;
            public bool HasRange;
            public float Min;
            public float Max;
            public float Step;
            public BridgeFloatDisplayMode DisplayMode;
        }

        private delegate bool RegisterSecretV12Delegate(
            string id,
            int categoryInt,
            string ownerModPackageId,
            string ownerModName,
            string[] relatedModPackageIds,
            string[] requiredModPackageIds,
            string[] anyRequiredModPackageIds,
            string titleKey,
            string hintKey,
            string revealKey,
            string fallbackTitle,
            string fallbackHint,
            string fallbackReveal,
            int prerequisiteFlagsInt,
            int observationFlagsInt,
            int combineModeInt,
            int observationLevelInt,
            float attentiveDurationSeconds,
            bool attentiveCumulative,
            bool observableAfterAction,
            bool allowMissedOpportunityLetter,
            string[] linkedOptionIds);

        private delegate void DrawFloatV12Delegate(Listing_Standard listing, string optionId, float standaloneValue, float min, float max, float step, int displayModeInt, string format, string suffix);
        private delegate void DrawIntV12Delegate(Listing_Standard listing, string optionId, int standaloneValue, int min, int max, int step, string suffix);

        private delegate bool RegisterSecretDelegate(
            string id,
            int categoryInt,
            string ownerModPackageId,
            string ownerModName,
            string[] relatedModPackageIds,
            string[] requiredModPackageIds,
            string titleKey,
            string hintKey,
            string revealKey,
            string fallbackTitle,
            string fallbackHint,
            string fallbackReveal,
            int observationFlagsInt,
            int combineModeInt,
            int observationLevelInt,
            float attentiveDurationSeconds,
            bool observableAfterAction,
            bool allowMissedOpportunityLetter,
            string[] linkedOptionIds);

        // Bound primitive-only delegates (zero custom SpoilCheck types across assemblies!)
        private static Func<bool> fnIsReady;
        private static RegisterSecretDelegate fnRegisterSecret;
        private static Func<string, string, string, string, string, string, int, string, string[], bool> fnRegisterOption;
        private static Func<string, Map, IntVec3, List<Thing>, float, Func<bool>, bool, bool> fnNotifyInstant;
        private static Func<string, Map, IntVec3, List<Thing>, float, Func<bool>, bool, long> fnOpenOpportunity;
        private static Action<long, Map, IntVec3, List<Thing>, float, Func<bool>, bool> fnUpdateOpportunity;
        private static Action<long> fnCloseOpportunity;
        private static Action<long> fnCancelOpportunity;
        private static Func<string, int> fnGetSecretState;
        private static Func<string, bool> fnIsOptionUnlocked;
        private static Func<string, bool, bool> fnGetEffectiveBool;
        private static Func<string, int, int> fnGetEffectiveInt;
        private static Func<string, float, float> fnGetEffectiveFloat;
        private static Func<string, string, string> fnGetEffectiveString;
        private static Action<Listing_Standard, string> fnDrawHeader;
        private static Action<Listing_Standard, string> fnDrawBool;
        private static Action<Listing_Standard, string, float, float, string, string> fnDrawFloat;
        private static Action<Listing_Standard, string, int, int, string> fnDrawInt;
        private static Action<Action> fnSubscribeOptionsChanged;
        // Optional ABI v1.1 additive delegates (null when running against an older v1.0 Spoil Check)
        private static Func<string, bool, bool> fnConfigureSecretAttentiveMode;
        private static Action<string, Action<Map, CellRect>> fnRegisterPhotoVisualDrawer;
        // Optional ABI v1.2 additive delegates (null when running against an older v1.0 / v1.1 Spoil Check)
        private static Func<string, bool, float, float, float, int, bool> fnConfigureOptionMetadata;
        private static Func<string, bool, bool> fnSetUnlockedBool;
        private static Func<string, int, bool> fnSetUnlockedInt;
        private static Func<string, float, bool> fnSetUnlockedFloat;
        private static Func<string, string, bool> fnSetUnlockedString;
        private static Func<string, bool> fnResetUnlockedOption;
        private static Func<string, int> fnResetUnlockedOptionsForMod;
        private static Action<string, string> fnReportStandaloneOptionValue;
        private static Func<string, string, bool> fnTryImportStandaloneOption;
        private static Func<string, int> fnImportUnlockedStandaloneOptionsForMod;
        private static Action<Listing_Standard, string, bool> fnDrawBoolV12;
        private static DrawFloatV12Delegate fnDrawFloatV12;
        private static DrawIntV12Delegate fnDrawIntV12;
        private static RegisterSecretV12Delegate fnRegisterSecretV12;
        private static Func<string, string[], bool> fnConfigureSecretAnyRequiredMods;
        private static Func<string, int, bool> fnConfigureSecretPrerequisites;
        private static Func<string, int> fnGetActiveOpportunityCount;
        private static Func<string, string[]> fnGetActiveOpportunitySecretIds;

        public static BridgeStatus Status
        {
            get
            {
                EnsureBound();
                return status;
            }
        }

        public static bool IsActive => Status == BridgeStatus.Active;

        public static void EnsureBound()
        {
            // SC-02: Fast O(1) early-return for all resolved states — INCLUDING NotInstalled!
            if (status == BridgeStatus.Active ||
                status == BridgeStatus.NotInstalled ||
                status == BridgeStatus.IncompatibleVersion ||
                status == BridgeStatus.Faulted)
            {
                return;
            }

            // If we already found the ABI type during early startup (NotYetInitialized),
            // check readiness directly via cached delegate without re-scanning AppDomain assemblies.
            if (status == BridgeStatus.NotYetInitialized && cachedAbiType != null && fnIsReady != null)
            {
                try
                {
                    if (!fnIsReady())
                        return;
                    BindAllDelegates(cachedAbiType);
                    status = BridgeStatus.Active;
                    TryReportCompatHandshake(cachedSpoilCheckAssembly, detectedHostMajor, detectedHostMinor, 0, "OK", string.Empty, MinAbiMinorVersion);
                    FlushQueuedRegistrations();
                }
                catch (Exception ex)
                {
                    status = BridgeStatus.Faulted;
                    TryReportCompatHandshake(cachedSpoilCheckAssembly, detectedHostMajor, detectedHostMinor, 4, "BIND_FAULT", $"Deferred bridge binding failed: {ex.GetType().Name}.", MinAbiMinorVersion);
                    Log.Warning($"[SpoilCheckBridge] Deferred binding failed safely: {ex.Message}");
                }
                return;
            }

            TryBindFromType(FindAbiType(), allowDeferredRetry: true);
        }

        /// <summary>
        /// Evaluates ABI compatibility against an explicit ABI type (used by QA tests to verify
        /// IncompatibleVersion handling against a Major != 1 ABI without modifying loaded assemblies).
        /// </summary>
        public static BridgeStatus ProbeAbiTypeCompatibility(Type abiType, out string diagnostic)
        {
            diagnostic = null;
            if (abiType == null)
            {
                diagnostic = "ABI type is null.";
                return BridgeStatus.NotInstalled;
            }
            try
            {
                var mMajor = abiType.GetMethod("GetApiMajorVersion", BindingFlags.Public | BindingFlags.Static);
                var mMinor = abiType.GetMethod("GetApiMinorVersion", BindingFlags.Public | BindingFlags.Static);
                var mReady = abiType.GetMethod("IsReady", BindingFlags.Public | BindingFlags.Static);
                if (mMajor == null || mMinor == null || mReady == null)
                {
                    diagnostic = "SpoilCheckAbiV1 missing version handshake methods.";
                    return BridgeStatus.IncompatibleVersion;
                }

                int major = (int)mMajor.Invoke(null, null);
                int minor = (int)mMinor.Invoke(null, null);
                if (major != ExpectedAbiMajorVersion || minor < MinAbiMinorVersion)
                {
                    diagnostic = $"SpoilCheck ABI v{major}.{minor} is incompatible with bridge expectation v{ExpectedAbiMajorVersion}.{MinAbiMinorVersion}+.";
                    return BridgeStatus.IncompatibleVersion;
                }

                bool ready = (bool)mReady.Invoke(null, null);
                return ready ? BridgeStatus.Active : BridgeStatus.NotYetInitialized;
            }
            catch (Exception ex)
            {
                diagnostic = ex.Message;
                return BridgeStatus.Faulted;
            }
        }

        private static void TryBindFromType(Type abiType, bool allowDeferredRetry)
        {
            try
            {
                if (abiType == null)
                {
                    // Even if SpoilCheckAbiV1 is absent (e.g. a future Spoil Check Major v2+ removed V1),
                    // check whether the SpoilCheck assembly itself is loaded so we can report the incompatibility
                    // through the ABI-major-independent SpoilCheckCompatEndpoint!
                    if (cachedSpoilCheckAssembly != null)
                    {
                        MarkIncompatible($"Loaded Spoil Check assembly does not expose SpoilCheckAbiV{ExpectedAbiMajorVersion}.");
                        TryReportCompatHandshake(
                            cachedSpoilCheckAssembly,
                            0,
                            0,
                            3,
                            "MISSING_ABI_MAJOR",
                            $"Mod bridge v{BridgeVersion} expects SpoilCheckAbiV{ExpectedAbiMajorVersion}, which is not exposed by the installed Spoil Check.",
                            MinAbiMinorVersion);
                        return;
                    }

                    status = BridgeStatus.NotInstalled;
                    // Schedule ONE deferred re-check after startup finishes in case SpoilCheck loads late,
                    // while keeping every call in the meantime O(1) with zero assembly rescans.
                    if (allowDeferredRetry && !notInstalledRecheckDone)
                    {
                        ScheduleDeferredNotInstalledRecheck();
                    }
                    return;
                }

                cachedAbiType = abiType;
                if (cachedSpoilCheckAssembly == null)
                    cachedSpoilCheckAssembly = abiType.Assembly;

                var mMajor = abiType.GetMethod("GetApiMajorVersion", BindingFlags.Public | BindingFlags.Static);
                var mMinor = abiType.GetMethod("GetApiMinorVersion", BindingFlags.Public | BindingFlags.Static);
                var mReady = abiType.GetMethod("IsReady", BindingFlags.Public | BindingFlags.Static);
                if (mMajor == null || mMinor == null || mReady == null)
                {
                    MarkIncompatible("SpoilCheckAbiV1 missing version handshake methods.");
                    TryReportCompatHandshake(
                        cachedSpoilCheckAssembly,
                        0,
                        0,
                        3,
                        "MISSING_HANDSHAKE",
                        "Installed Spoil Check ABI is missing required version handshake methods.",
                        MinAbiMinorVersion);
                    return;
                }

                int major = (int)mMajor.Invoke(null, null);
                int minor = (int)mMinor.Invoke(null, null);
                detectedHostMajor = major;
                detectedHostMinor = minor;
                if (major != ExpectedAbiMajorVersion || minor < MinAbiMinorVersion)
                {
                    string reason = $"SpoilCheck ABI v{major}.{minor} is incompatible with bridge expectation v{ExpectedAbiMajorVersion}.{MinAbiMinorVersion}+.";
                    MarkIncompatible(reason);
                    // Host older than bridge expectation -> Update Spoil Check (2); Host newer major -> Contact mod author (3)
                    int compatStatus = (major < ExpectedAbiMajorVersion || (major == ExpectedAbiMajorVersion && minor < MinAbiMinorVersion)) ? 2 : 3;
                    string reasonCode = major < ExpectedAbiMajorVersion ? "HOST_TOO_OLD_MAJOR"
                        : major > ExpectedAbiMajorVersion ? "HOST_TOO_NEW_MAJOR"
                        : "HOST_TOO_OLD_MINOR";
                    TryReportCompatHandshake(cachedSpoilCheckAssembly, major, minor, compatStatus, reasonCode, reason, MinAbiMinorVersion);
                    return;
                }

                fnIsReady = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), mReady);
                if (!fnIsReady())
                {
                    status = BridgeStatus.NotYetInitialized;
                    if (allowDeferredRetry)
                        ScheduleDeferredFlush();
                    return;
                }

                BindAllDelegates(abiType);
                status = BridgeStatus.Active;
                TryReportCompatHandshake(cachedSpoilCheckAssembly, major, minor, 0, "OK", string.Empty, MinAbiMinorVersion);
                FlushQueuedRegistrations();
            }
            catch (Exception ex)
            {
                status = BridgeStatus.Faulted;
                TryReportCompatHandshake(cachedSpoilCheckAssembly, detectedHostMajor, detectedHostMinor, 4, "BIND_FAULT", $"Bridge binding fault: {ex.GetType().Name}.", MinAbiMinorVersion);
                Log.Warning($"[SpoilCheckBridge] Binding failed safely; continuing without Spoil Check integration: {ex.Message}");
            }
        }

        private static Type FindAbiType()
        {
            AssemblyScanCount++;
            cachedSpoilCheckAssembly = null;
            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                var asm = assemblies[i];
                if (asm == null) continue;
                var name = asm.GetName().Name;
                if (!string.Equals(name, "SpoilCheck", StringComparison.OrdinalIgnoreCase))
                    continue;
                cachedSpoilCheckAssembly = asm;
                return asm.GetType("SpoilCheck.Api.SpoilCheckAbiV1", throwOnError: false);
            }
            return null;
        }

        private static void ResolveCallerModIdentity(out string packageId, out string modName)
        {
            if (!string.IsNullOrEmpty(cachedOwnerModPackageId))
            {
                packageId = cachedOwnerModPackageId;
                modName = cachedOwnerModName;
                return;
            }

            var myAsm = typeof(SpoilCheckBridge).Assembly;
            try
            {
                var mods = LoadedModManager.RunningModsListForReading;
                if (mods != null)
                {
                    for (int i = 0; i < mods.Count; i++)
                    {
                        var mod = mods[i];
                        var asms = mod?.assemblies?.loadedAssemblies;
                        if (asms == null) continue;
                        for (int j = 0; j < asms.Count; j++)
                        {
                            if (asms[j] == myAsm)
                            {
                                cachedOwnerModPackageId = mod.PackageIdPlayerFacing ?? mod.PackageId ?? myAsm.GetName().Name;
                                cachedOwnerModName = !string.IsNullOrWhiteSpace(mod.Name) ? mod.Name : cachedOwnerModPackageId;
                                packageId = cachedOwnerModPackageId;
                                modName = cachedOwnerModName;
                                return;
                            }
                        }
                    }
                }
            }
            catch
            {
                // Safe fallback if called before RunningModsListForReading is populated
            }

            string fallback = myAsm?.GetName()?.Name ?? "unknown.mod";
            packageId = fallback;
            modName = fallback;
        }

        /// <summary>
        /// Reports strictly technical compatibility status (ZERO secret IDs or content) via the
        /// ABI-major-independent SpoilCheck.Compat.SpoilCheckCompatEndpoint when present.
        /// Silent no-op when Spoil Check is absent or predates SpoilCheckCompatEndpoint.
        /// </summary>
        private static void TryReportCompatHandshake(
            Assembly spoilCheckAsm,
            int hostMajor,
            int hostMinor,
            int statusCode,
            string reasonCode,
            string detailMessage,
            int effectiveMinMinor)
        {
            if (spoilCheckAsm == null)
                return;
            try
            {
                var endpoint = spoilCheckAsm.GetType("SpoilCheck.Compat.SpoilCheckCompatEndpoint", throwOnError: false);
                var m = endpoint?.GetMethod("ReportBridgeHandshake", BindingFlags.Public | BindingFlags.Static);
                if (m == null)
                    return;

                ResolveCallerModIdentity(out string pkgId, out string modName);
                m.Invoke(null, new object[]
                {
                    pkgId,
                    modName,
                    BridgeVersion,
                    ExpectedAbiMajorVersion,
                    effectiveMinMinor,
                    hostMajor,
                    hostMinor,
                    statusCode,
                    reasonCode ?? "OK",
                    detailMessage ?? string.Empty
                });
            }
            catch
            {
                // Never disrupt mod startup if compatibility reporting fails
            }
        }

        private static void BindAllDelegates(Type t)
        {
            fnRegisterSecret = Bind<RegisterSecretDelegate>(t, "RegisterSecret");
            fnRegisterOption = Bind<Func<string, string, string, string, string, string, int, string, string[], bool>>(t, "RegisterOption");
            fnNotifyInstant = Bind<Func<string, Map, IntVec3, List<Thing>, float, Func<bool>, bool, bool>>(t, "NotifyInstant");
            fnOpenOpportunity = Bind<Func<string, Map, IntVec3, List<Thing>, float, Func<bool>, bool, long>>(t, "OpenOpportunity");
            fnUpdateOpportunity = Bind<Action<long, Map, IntVec3, List<Thing>, float, Func<bool>, bool>>(t, "UpdateOpportunity");
            fnCloseOpportunity = Bind<Action<long>>(t, "CloseOpportunity");
            fnCancelOpportunity = Bind<Action<long>>(t, "CancelOpportunity");
            fnGetSecretState = Bind<Func<string, int>>(t, "GetSecretState");
            fnIsOptionUnlocked = Bind<Func<string, bool>>(t, "IsOptionUnlocked");
            fnGetEffectiveBool = Bind<Func<string, bool, bool>>(t, "GetEffectiveBool");
            fnGetEffectiveInt = Bind<Func<string, int, int>>(t, "GetEffectiveInt");
            fnGetEffectiveFloat = Bind<Func<string, float, float>>(t, "GetEffectiveFloat");
            fnGetEffectiveString = Bind<Func<string, string, string>>(t, "GetEffectiveString");
            fnDrawHeader = Bind<Action<Listing_Standard, string>>(t, "DrawModSecretOptionsHeader");
            fnDrawBool = Bind<Action<Listing_Standard, string>>(t, "DrawBoolSecretOption");
            fnDrawFloat = Bind<Action<Listing_Standard, string, float, float, string, string>>(t, "DrawFloatSecretOption");
            fnDrawInt = Bind<Action<Listing_Standard, string, int, int, string>>(t, "DrawIntSecretOption");
            fnSubscribeOptionsChanged = Bind<Action<Action>>(t, "SubscribeEffectiveOptionsChanged");
            // Optional v1.1 methods: bind softly if available
            fnConfigureSecretAttentiveMode = TryBindOptional<Func<string, bool, bool>>(t, "ConfigureSecretAttentiveMode");
            fnRegisterPhotoVisualDrawer = TryBindOptional<Action<string, Action<Map, CellRect>>>(t, "RegisterPhotoVisualDrawer");
            // Optional v1.2 methods: bind softly if available
            fnConfigureOptionMetadata = TryBindOptional<Func<string, bool, float, float, float, int, bool>>(t, "ConfigureOptionMetadata");
            fnSetUnlockedBool = TryBindOptional<Func<string, bool, bool>>(t, "SetUnlockedBool");
            fnSetUnlockedInt = TryBindOptional<Func<string, int, bool>>(t, "SetUnlockedInt");
            fnSetUnlockedFloat = TryBindOptional<Func<string, float, bool>>(t, "SetUnlockedFloat");
            fnSetUnlockedString = TryBindOptional<Func<string, string, bool>>(t, "SetUnlockedString");
            fnResetUnlockedOption = TryBindOptional<Func<string, bool>>(t, "ResetUnlockedOption");
            fnResetUnlockedOptionsForMod = TryBindOptional<Func<string, int>>(t, "ResetUnlockedOptionsForMod");
            fnReportStandaloneOptionValue = TryBindOptional<Action<string, string>>(t, "ReportStandaloneOptionValue");
            fnTryImportStandaloneOption = TryBindOptional<Func<string, string, bool>>(t, "TryImportStandaloneOption");
            fnImportUnlockedStandaloneOptionsForMod = TryBindOptional<Func<string, int>>(t, "ImportUnlockedStandaloneOptionsForMod");
            fnDrawBoolV12 = TryBindOptional<Action<Listing_Standard, string, bool>>(t, "DrawBoolSecretOptionV12");
            fnDrawFloatV12 = TryBindOptional<DrawFloatV12Delegate>(t, "DrawFloatSecretOptionV12");
            fnDrawIntV12 = TryBindOptional<DrawIntV12Delegate>(t, "DrawIntSecretOptionV12");
            fnRegisterSecretV12 = TryBindOptional<RegisterSecretV12Delegate>(t, "RegisterSecretV12");
            fnConfigureSecretAnyRequiredMods = TryBindOptional<Func<string, string[], bool>>(t, "ConfigureSecretAnyRequiredMods");
            fnConfigureSecretPrerequisites = TryBindOptional<Func<string, int, bool>>(t, "ConfigureSecretPrerequisites");
            fnGetActiveOpportunityCount = TryBindOptional<Func<string, int>>(t, "GetActiveOpportunityCount");
            fnGetActiveOpportunitySecretIds = TryBindOptional<Func<string, string[]>>(t, "GetActiveOpportunitySecretIds");
        }

        private static TDelegate Bind<TDelegate>(Type t, string methodName) where TDelegate : Delegate
        {
            var m = t.GetMethod(methodName, BindingFlags.Public | BindingFlags.Static);
            if (m == null)
                throw new MissingMethodException(t.FullName, methodName);
            return (TDelegate)Delegate.CreateDelegate(typeof(TDelegate), m);
        }

        private static TDelegate TryBindOptional<TDelegate>(Type t, string methodName) where TDelegate : Delegate
        {
            var m = t.GetMethod(methodName, BindingFlags.Public | BindingFlags.Static);
            return m != null ? (TDelegate)Delegate.CreateDelegate(typeof(TDelegate), m) : null;
        }

        private static void MarkIncompatible(string reason)
        {
            status = BridgeStatus.IncompatibleVersion;
            if (!loggedIncompatible)
            {
                loggedIncompatible = true;
                Log.Warning($"[SpoilCheckBridge] {reason}");
            }
        }

        private static void ScheduleDeferredNotInstalledRecheck()
        {
            if (flushScheduled || notInstalledRecheckDone)
                return;
            flushScheduled = true;
            LongEventHandler.ExecuteWhenFinished(() =>
            {
                flushScheduled = false;
                if (notInstalledRecheckDone)
                    return;
                notInstalledRecheckDone = true;
                if (status == BridgeStatus.NotInstalled)
                {
                    Type lateType = FindAbiType();
                    if (lateType != null)
                    {
                        status = BridgeStatus.NotYetBound;
                        TryBindFromType(lateType, allowDeferredRetry: false);
                    }
                }
            });
        }

        private static void ScheduleDeferredFlush()
        {
            if (flushScheduled)
                return;
            flushScheduled = true;
            LongEventHandler.ExecuteWhenFinished(() =>
            {
                flushScheduled = false;
                if (status == BridgeStatus.NotYetInitialized || status == BridgeStatus.NotYetBound)
                {
                    EnsureBound();
                }
            });
        }

        private static void FlushQueuedRegistrations()
        {
            if (status != BridgeStatus.Active)
                return;

            for (int i = 0; i < queuedSecrets.Count; i++)
                InvokeRegisterSecret(queuedSecrets[i]);
            queuedSecrets.Clear();

            for (int i = 0; i < queuedAttentiveModes.Count; i++)
            {
                var kv = queuedAttentiveModes[i];
                if (fnConfigureSecretAttentiveMode != null)
                    SafeCall(() => fnConfigureSecretAttentiveMode(kv.Key, kv.Value), false);
            }
            queuedAttentiveModes.Clear();

            for (int i = 0; i < queuedAnyRequiredMods.Count; i++)
            {
                var kv = queuedAnyRequiredMods[i];
                if (fnConfigureSecretAnyRequiredMods != null)
                    SafeCall(() => fnConfigureSecretAnyRequiredMods(kv.Key, kv.Value), false);
                else
                    WarnUnsupportedV12Secret(kv.Key, "AnyRequiredMods");
            }
            queuedAnyRequiredMods.Clear();

            for (int i = 0; i < queuedPrerequisiteFlags.Count; i++)
            {
                var kv = queuedPrerequisiteFlags[i];
                if (fnConfigureSecretPrerequisites != null)
                    SafeCall(() => fnConfigureSecretPrerequisites(kv.Key, (int)kv.Value), false);
                else
                    WarnUnsupportedV12Secret(kv.Key, "PrerequisiteFlags");
            }
            queuedPrerequisiteFlags.Clear();

            for (int i = 0; i < queuedOptions.Count; i++)
                InvokeRegisterOption(queuedOptions[i]);
            queuedOptions.Clear();

            for (int i = 0; i < queuedOptionMetadata.Count; i++)
            {
                var m = queuedOptionMetadata[i];
                if (fnConfigureOptionMetadata != null)
                    SafeCall(() => fnConfigureOptionMetadata(m.OptionId, m.HasRange, m.Min, m.Max, m.Step, (int)m.DisplayMode), false);
            }
            queuedOptionMetadata.Clear();

            for (int i = 0; i < queuedOptionListeners.Count; i++)
                SafeCall(() => fnSubscribeOptionsChanged(queuedOptionListeners[i]));
            queuedOptionListeners.Clear();

            for (int i = 0; i < queuedVisualDrawers.Count; i++)
            {
                var kv = queuedVisualDrawers[i];
                if (fnRegisterPhotoVisualDrawer != null)
                    SafeCall(() => fnRegisterPhotoVisualDrawer(kv.Key, kv.Value));
            }
            queuedVisualDrawers.Clear();

            // Notify ready listeners AFTER all queued registrations have been flushed
            if (queuedReadyListeners.Count > 0)
            {
                var snapshot = new List<Action>(queuedReadyListeners);
                queuedReadyListeners.Clear();
                for (int i = 0; i < snapshot.Count; i++)
                    SafeCall(snapshot[i]);
            }
        }

        public static bool RegisterSecret(BridgeSecretRegistration reg)
        {
            if (reg == null) return false;
            EnsureBound();
            if (status == BridgeStatus.NotYetInitialized)
            {
                queuedSecrets.Add(reg);
                return true;
            }
            if (status != BridgeStatus.Active)
                return false;
            return InvokeRegisterSecret(reg);
        }

        private static bool InvokeRegisterSecret(BridgeSecretRegistration r)
        {
            bool hasAnyReq = r.AnyRequiredModPackageIds != null && r.AnyRequiredModPackageIds.Length > 0;
            bool hasPrereqs = r.PrerequisiteFlags != BridgeObservationFlags.None;

            // Safe degradation on older v1.0 / v1.1 hosts:
            // NEVER silently register a secret whose AnyRequiredMods or PrerequisiteFlags cannot be enforced!
            if (hasAnyReq || hasPrereqs)
            {
                if (fnRegisterSecretV12 != null)
                {
                    return SafeCall(() => fnRegisterSecretV12(
                        r.Id,
                        (int)r.Category,
                        r.OwnerModPackageId,
                        r.OwnerModName,
                        r.RelatedModPackageIds,
                        r.RequiredModPackageIds,
                        r.AnyRequiredModPackageIds,
                        r.TitleKey,
                        r.HintKey,
                        r.RevealKey,
                        r.FallbackTitle,
                        r.FallbackHint,
                        r.FallbackReveal,
                        (int)r.PrerequisiteFlags,
                        (int)r.ObservationFlags,
                        (int)r.CombineMode,
                        (int)r.ObservationLevel,
                        r.AttentiveDurationSeconds,
                        r.AttentiveCumulative,
                        r.ObservableAfterAction,
                        r.AllowMissedOpportunityLetter,
                        r.LinkedOptionIds), false);
                }

                string feature = hasAnyReq && hasPrereqs ? "AnyRequiredMods + PrerequisiteFlags"
                    : hasAnyReq ? "AnyRequiredMods" : "PrerequisiteFlags";
                WarnUnsupportedV12Secret(r.Id, feature);
                return false;
            }

            bool ok = SafeCall(() => fnRegisterSecret(
                r.Id,
                (int)r.Category,
                r.OwnerModPackageId,
                r.OwnerModName,
                r.RelatedModPackageIds,
                r.RequiredModPackageIds,
                r.TitleKey,
                r.HintKey,
                r.RevealKey,
                r.FallbackTitle,
                r.FallbackHint,
                r.FallbackReveal,
                (int)r.ObservationFlags,
                (int)r.CombineMode,
                (int)r.ObservationLevel,
                r.AttentiveDurationSeconds,
                r.ObservableAfterAction,
                r.AllowMissedOpportunityLetter,
                r.LinkedOptionIds), false);

            if (ok && r.AttentiveCumulative && fnConfigureSecretAttentiveMode != null)
            {
                SafeCall(() => fnConfigureSecretAttentiveMode(r.Id, true), false);
            }
            return ok;
        }

        private static void WarnUnsupportedV12Secret(string secretId, string feature)
        {
            string key = $"{secretId}::{feature}";
            if (warnedUnsupportedV12Secrets.Add(key))
            {
                skippedV12SecretCount++;
                Log.Warning($"[SpoilCheckBridge] Skipped secret '{secretId}': requires Spoil Check API v1.2+ ({feature}), which is not supported by the loaded Spoil Check host. Other compatible secrets remain active.");
                // Report sanitized count only — NEVER leak secretId into compatibility diagnostics!
                TryReportCompatHandshake(
                    cachedSpoilCheckAssembly,
                    detectedHostMajor,
                    detectedHostMinor,
                    1, // DegradedUpdateSpoilCheck
                    "UNSUPPORTED_V12_RESTRICTIONS",
                    $"{skippedV12SecretCount} secret entry/entries require Spoil Check API v1.2+ (AnyRequiredMods / PrerequisiteFlags) not supported by installed API v{detectedHostMajor}.{detectedHostMinor}.",
                    2);
            }
        }

        /// <summary>
        /// Additive v1.2: configures OR-required mod dependencies (AnyRequiredMods) for an already-registered secret.
        /// Returns false with a warning on older v1.0 / v1.1 hosts that do not enforce AnyRequiredMods.
        /// </summary>
        public static bool ConfigureSecretAnyRequiredMods(string secretId, string[] anyRequiredModPackageIds)
        {
            if (string.IsNullOrEmpty(secretId)) return false;
            EnsureBound();
            if (status == BridgeStatus.NotYetInitialized)
            {
                queuedAnyRequiredMods.Add(new KeyValuePair<string, string[]>(secretId, anyRequiredModPackageIds));
                return true;
            }
            if (status != BridgeStatus.Active)
                return false;
            if (fnConfigureSecretAnyRequiredMods == null)
            {
                WarnUnsupportedV12Secret(secretId, "AnyRequiredMods");
                return false;
            }
            return SafeCall(() => fnConfigureSecretAnyRequiredMods(secretId, anyRequiredModPackageIds), false);
        }

        /// <summary>
        /// Additive v1.2: configures explicit mandatory AND PrerequisiteFlags evaluated before ObservationFlags.
        /// Returns false with a warning on older v1.0 / v1.1 hosts that do not enforce PrerequisiteFlags.
        /// </summary>
        public static bool ConfigureSecretPrerequisites(string secretId, BridgeObservationFlags prerequisiteFlags)
        {
            if (string.IsNullOrEmpty(secretId)) return false;
            EnsureBound();
            if (status == BridgeStatus.NotYetInitialized)
            {
                queuedPrerequisiteFlags.Add(new KeyValuePair<string, BridgeObservationFlags>(secretId, prerequisiteFlags));
                return true;
            }
            if (status != BridgeStatus.Active)
                return false;
            if (fnConfigureSecretPrerequisites == null)
            {
                WarnUnsupportedV12Secret(secretId, "PrerequisiteFlags");
                return false;
            }
            return SafeCall(() => fnConfigureSecretPrerequisites(secretId, (int)prerequisiteFlags), false);
        }

        /// <summary>
        /// Additive v1.2: registers a callback invoked once when the bridge is Active (immediately if already Active,
        /// or right after deferred startup binding finishes). Never fires when Spoil Check is absent or incompatible.
        /// </summary>
        public static void SubscribeBridgeReady(Action callback)
        {
            if (callback == null) return;
            EnsureBound();
            if (status == BridgeStatus.Active)
            {
                SafeCall(callback);
                return;
            }
            if (status == BridgeStatus.NotYetInitialized || status == BridgeStatus.NotYetBound ||
                (status == BridgeStatus.NotInstalled && !notInstalledRecheckDone))
            {
                queuedReadyListeners.Add(callback);
            }
        }

        /// <summary>
        /// Additive v1.2 diagnostic: returns the number of currently open observation opportunities
        /// (all mods when modPackageId is null/empty, or filtered by owner mod packageId).
        /// Returns 0 when Spoil Check is absent or running an older v1.0/v1.1 host.
        /// </summary>
        public static int GetActiveOpportunityCount(string modPackageId = null)
        {
            if (!IsActive || fnGetActiveOpportunityCount == null) return 0;
            return SafeCall(() => fnGetActiveOpportunityCount(modPackageId), 0);
        }

        /// <summary>
        /// Additive v1.2 diagnostic: returns distinct secret IDs currently having open observation opportunities.
        /// Returns an empty array when Spoil Check is absent or running an older v1.0/v1.1 host.
        /// </summary>
        public static string[] GetActiveOpportunitySecretIds(string modPackageId = null)
        {
            if (!IsActive || fnGetActiveOpportunitySecretIds == null) return Array.Empty<string>();
            return SafeCall(() => fnGetActiveOpportunitySecretIds(modPackageId) ?? Array.Empty<string>(), Array.Empty<string>());
        }

        /// <summary>
        /// Additive v1.1: configures whether an Attentive-level secret accumulates observation time
        /// cumulatively (true) or requires continuous observation (false, default).
        /// Returns true if applied immediately or queued pending startup; false when Spoil Check is
        /// absent, inactive, invalid, or running an older ABI v1.0 host.
        /// </summary>
        public static bool ConfigureSecretAttentiveMode(string secretId, bool cumulative)
        {
            if (string.IsNullOrEmpty(secretId)) return false;
            EnsureBound();
            if (status == BridgeStatus.NotYetInitialized)
            {
                queuedAttentiveModes.Add(new KeyValuePair<string, bool>(secretId, cumulative));
                return true;
            }
            if (status != BridgeStatus.Active || fnConfigureSecretAttentiveMode == null)
                return false;
            return SafeCall(() => fnConfigureSecretAttentiveMode(secretId, cumulative), false);
        }

        /// <summary>
        /// Additive v1.1: registers a pure-visual rendering callback invoked during offscreen photography
        /// so custom off-Thing Waylith shaders/meshes appear in Polaroids without executing MapComponentUpdate().
        /// Safe no-op when Spoil Check is absent or running an older ABI v1.0 host.
        /// </summary>
        public static void RegisterPhotoVisualDrawer(string modPackageId, Action<Map, CellRect> drawer)
        {
            if (drawer == null) return;
            EnsureBound();
            if (status == BridgeStatus.NotYetInitialized)
            {
                queuedVisualDrawers.Add(new KeyValuePair<string, Action<Map, CellRect>>(modPackageId, drawer));
                return;
            }
            if (!IsActive || fnRegisterPhotoVisualDrawer == null) return;
            SafeCall(() => fnRegisterPhotoVisualDrawer(modPackageId, drawer));
        }

        public static bool RegisterOption(BridgeOptionRegistration opt)
        {
            if (opt == null) return false;
            EnsureBound();
            if (status == BridgeStatus.NotYetInitialized)
            {
                queuedOptions.Add(opt);
                return true;
            }
            if (status != BridgeStatus.Active)
                return false;
            return InvokeRegisterOption(opt);
        }

        private static bool InvokeRegisterOption(BridgeOptionRegistration o)
        {
            bool ok = SafeCall(() => fnRegisterOption(
                o.OptionId,
                o.ModPackageId,
                o.LabelKey,
                o.TooltipKey,
                o.FallbackLabel,
                o.FallbackTooltip,
                o.ValueTypeCode,
                o.SerializedDefault,
                o.RequiredSecretIds), false);

            if (ok && (o.HasRange || o.Step > 0f || o.DisplayMode != BridgeFloatDisplayMode.Raw) && fnConfigureOptionMetadata != null)
            {
                SafeCall(() => fnConfigureOptionMetadata(o.OptionId, o.HasRange, o.MinValue, o.MaxValue, o.Step, (int)o.DisplayMode), false);
            }
            return ok;
        }

        /// <summary>
        /// Additive v1.2: configures optional declared range, step, and float display mode for an option.
        /// Safe no-op returning false when Spoil Check is absent or running an older ABI v1.0 / v1.1 host.
        /// </summary>
        public static bool ConfigureOptionMetadata(string optionId, bool hasRange, float min, float max, float step = 0f, BridgeFloatDisplayMode displayMode = BridgeFloatDisplayMode.Raw)
        {
            if (string.IsNullOrEmpty(optionId)) return false;
            EnsureBound();
            if (status == BridgeStatus.NotYetInitialized)
            {
                queuedOptionMetadata.Add(new QueuedOptionMetadata
                {
                    OptionId = optionId,
                    HasRange = hasRange,
                    Min = min,
                    Max = max,
                    Step = step,
                    DisplayMode = displayMode
                });
                return true;
            }
            if (status != BridgeStatus.Active || fnConfigureOptionMetadata == null)
                return false;
            return SafeCall(() => fnConfigureOptionMetadata(optionId, hasRange, min, max, step, (int)displayMode), false);
        }

        public static bool NotifyInstant(string secretId, BridgeOpportunityContext ctx)
        {
            if (!IsActive || ctx == null) return false;
            return SafeCall(() => fnNotifyInstant(secretId, ctx.Map, ctx.FocusCell, ctx.Subjects, ctx.FramingRadiusCells, ctx.CustomPredicate, ctx.HideLocationInLetter), false);
        }

        public static long OpenOpportunity(string secretId, BridgeOpportunityContext ctx)
        {
            if (!IsActive || ctx == null) return 0;
            return SafeCall(() => fnOpenOpportunity(secretId, ctx.Map, ctx.FocusCell, ctx.Subjects, ctx.FramingRadiusCells, ctx.CustomPredicate, ctx.HideLocationInLetter), 0L);
        }

        public static void UpdateOpportunity(long handle, BridgeOpportunityContext ctx)
        {
            if (!IsActive || handle <= 0 || ctx == null) return;
            SafeCall(() => fnUpdateOpportunity(handle, ctx.Map, ctx.FocusCell, ctx.Subjects, ctx.FramingRadiusCells, ctx.CustomPredicate, ctx.HideLocationInLetter));
        }

        public static void CloseOpportunity(long handle)
        {
            if (!IsActive || handle <= 0) return;
            SafeCall(() => fnCloseOpportunity(handle));
        }

        public static void CancelOpportunity(long handle)
        {
            if (!IsActive || handle <= 0) return;
            SafeCall(() => fnCancelOpportunity(handle));
        }

        public static BridgeSecretState GetSecretState(string secretId)
        {
            if (!IsActive) return BridgeSecretState.Hidden;
            return (BridgeSecretState)SafeCall(() => fnGetSecretState(secretId), 0);
        }

        public static bool IsOptionUnlocked(string optionId)
        {
            if (!IsActive) return true; // Without Spoil Check, mod keeps its own settings accessible
            return SafeCall(() => fnIsOptionUnlocked(optionId), true);
        }

        public static bool GetEffectiveBool(string optionId, bool modDefault, bool localFallbackValue)
        {
            if (!IsActive) return localFallbackValue;
            return SafeCall(() => fnGetEffectiveBool(optionId, modDefault), modDefault);
        }

        public static int GetEffectiveInt(string optionId, int modDefault, int localFallbackValue)
        {
            if (!IsActive) return localFallbackValue;
            return SafeCall(() => fnGetEffectiveInt(optionId, modDefault), modDefault);
        }

        public static float GetEffectiveFloat(string optionId, float modDefault, float localFallbackValue)
        {
            if (!IsActive) return localFallbackValue;
            return SafeCall(() => fnGetEffectiveFloat(optionId, modDefault), modDefault);
        }

        public static string GetEffectiveString(string optionId, string modDefault, string localFallbackValue)
        {
            if (!IsActive) return localFallbackValue;
            return SafeCall(() => fnGetEffectiveString(optionId, modDefault), modDefault);
        }

        /// <summary>
        /// Additive v1.2: sets an already-unlocked bool option in the active profile.
        /// Returns false without modifying anything if locked, wrong type, absent, or on older ABI v1.0/v1.1 host.
        /// </summary>
        public static bool SetUnlockedBool(string optionId, bool value)
        {
            if (!IsActive || fnSetUnlockedBool == null) return false;
            return SafeCall(() => fnSetUnlockedBool(optionId, value), false);
        }

        /// <summary>
        /// Additive v1.2: sets an already-unlocked int option in the active profile (clamped to declared bounds/step).
        /// </summary>
        public static bool SetUnlockedInt(string optionId, int value)
        {
            if (!IsActive || fnSetUnlockedInt == null) return false;
            return SafeCall(() => fnSetUnlockedInt(optionId, value), false);
        }

        /// <summary>
        /// Additive v1.2: sets an already-unlocked float option in the active profile (rejects NaN/Infinity; clamped to declared bounds/step).
        /// </summary>
        public static bool SetUnlockedFloat(string optionId, float value)
        {
            if (!IsActive || fnSetUnlockedFloat == null) return false;
            return SafeCall(() => fnSetUnlockedFloat(optionId, value), false);
        }

        /// <summary>
        /// Additive v1.2: sets an already-unlocked string option in the active profile.
        /// </summary>
        public static bool SetUnlockedString(string optionId, string value)
        {
            if (!IsActive || fnSetUnlockedString == null) return false;
            return SafeCall(() => fnSetUnlockedString(optionId, value), false);
        }

        /// <summary>
        /// Additive v1.2: resets a single already-unlocked option to mod default in the active profile.
        /// </summary>
        public static bool ResetUnlockedOption(string optionId)
        {
            if (!IsActive || fnResetUnlockedOption == null) return false;
            return SafeCall(() => fnResetUnlockedOption(optionId), false);
        }

        /// <summary>
        /// Additive v1.2: resets all already-unlocked secret options of a mod to their mod defaults in the active profile.
        /// Locked options, other profiles, and standalone settings are never modified.
        /// </summary>
        public static int ResetUnlockedOptionsForMod(string modPackageId)
        {
            if (!IsActive || fnResetUnlockedOptionsForMod == null) return 0;
            return SafeCall(() => fnResetUnlockedOptionsForMod(modPackageId), 0);
        }

        /// <summary>
        /// Additive v1.2: reports a mod's current standalone ModSettings value (in-memory only) so the header
        /// can show a sober non-revealing notice for locked customizations and voluntary import actions for unlocked options.
        /// </summary>
        public static void ReportStandaloneOptionValue(string optionId, string serializedStandaloneValue)
        {
            if (!IsActive || fnReportStandaloneOptionValue == null) return;
            SafeCall(() => fnReportStandaloneOptionValue(optionId, serializedStandaloneValue));
        }

        public static bool TryImportStandaloneOption(string optionId, string serializedStandaloneValue = null)
        {
            if (!IsActive || fnTryImportStandaloneOption == null) return false;
            return SafeCall(() => fnTryImportStandaloneOption(optionId, serializedStandaloneValue), false);
        }

        public static int ImportUnlockedStandaloneOptionsForMod(string modPackageId)
        {
            if (!IsActive || fnImportUnlockedStandaloneOptionsForMod == null) return 0;
            return SafeCall(() => fnImportUnlockedStandaloneOptionsForMod(modPackageId), 0);
        }

        public static void DrawModSecretOptionsHeader(Listing_Standard listing, string modPackageId)
        {
            if (!IsActive) return;
            SafeCall(() => fnDrawHeader(listing, modPackageId));
        }

        public static void DrawBoolSecretOption(Listing_Standard listing, string optionId, string fallbackLabel, ref bool fallbackSettingValue, string fallbackTooltip = null)
        {
            if (!IsActive)
            {
                listing.CheckboxLabeled(fallbackLabel, ref fallbackSettingValue, fallbackTooltip);
                return;
            }
            bool standalone = fallbackSettingValue;
            if (fnDrawBoolV12 != null)
                SafeCall(() => fnDrawBoolV12(listing, optionId, standalone));
            else
                SafeCall(() => fnDrawBool(listing, optionId));
        }

        public static void DrawFloatSecretOption(Listing_Standard listing, string optionId, string fallbackLabel, ref float fallbackSettingValue, float min, float max, string format = "0.#", string suffix = "")
        {
            if (!IsActive)
            {
                string formatted = FormatFloatStandalone(fallbackSettingValue, BridgeFloatDisplayMode.Raw, format, suffix);
                listing.Label(FormatLabelValueStandalone(fallbackLabel, formatted));
                fallbackSettingValue = listing.Slider(fallbackSettingValue, min, max);
                return;
            }
            float standalone = fallbackSettingValue;
            if (fnDrawFloatV12 != null)
                SafeCall(() => fnDrawFloatV12(listing, optionId, standalone, min, max, 0f, -1, format ?? "0.#", suffix ?? ""));
            else
                SafeCall(() => fnDrawFloat(listing, optionId, min, max, format, suffix));
        }

        /// <summary>
        /// Additive v1.2 overload supporting configurable step, localized display modes (Raw / PercentRatio / PercentDirect / Multiplier),
        /// standalone tooltips, and voluntary standalone migration. Uses a struct parameter to guarantee zero CS0121 ambiguity.
        /// </summary>
        public static void DrawFloatSecretOption(Listing_Standard listing, string optionId, string fallbackLabel, ref float fallbackSettingValue, float min, float max, BridgeFloatOptionFormat options)
        {
            string fmt = string.IsNullOrEmpty(options.Format) ? "0.#" : options.Format;
            string suf = options.Suffix ?? string.Empty;
            float step = options.Step > 0f ? options.Step : 0f;

            if (!IsActive)
            {
                string formatted = FormatFloatStandalone(fallbackSettingValue, options.DisplayMode, fmt, suf);
                listing.Label(FormatLabelValueStandalone(fallbackLabel, formatted), tooltip: string.IsNullOrEmpty(options.FallbackTooltip) ? null : options.FallbackTooltip);
                float next = listing.Slider(fallbackSettingValue, min, max);
                if (step > 0f)
                    next = min + (float)Math.Round((next - min) / step) * step;
                fallbackSettingValue = Math.Max(min, Math.Min(max, next));
                return;
            }

            float standalone = fallbackSettingValue;
            if (fnDrawFloatV12 != null)
                SafeCall(() => fnDrawFloatV12(listing, optionId, standalone, min, max, step, (int)options.DisplayMode, fmt, suf));
            else
                SafeCall(() => fnDrawFloat(listing, optionId, min, max, fmt, suf));
        }

        public static void DrawIntSecretOption(Listing_Standard listing, string optionId, string fallbackLabel, ref int fallbackSettingValue, int min, int max, string suffix = "")
        {
            if (!IsActive)
            {
                string formatted = FormatIntStandalone(fallbackSettingValue, suffix);
                listing.Label(FormatLabelValueStandalone(fallbackLabel, formatted));
                fallbackSettingValue = (int)Math.Round(listing.Slider(fallbackSettingValue, min, max));
                return;
            }
            int standalone = fallbackSettingValue;
            if (fnDrawIntV12 != null)
                SafeCall(() => fnDrawIntV12(listing, optionId, standalone, min, max, 1, suffix ?? ""));
            else
                SafeCall(() => fnDrawInt(listing, optionId, min, max, suffix));
        }

        /// <summary>
        /// Additive v1.2 overload supporting configurable integer step, localized suffix, standalone tooltip,
        /// and voluntary standalone migration. Uses a struct parameter to guarantee zero CS0121 ambiguity.
        /// </summary>
        public static void DrawIntSecretOption(Listing_Standard listing, string optionId, string fallbackLabel, ref int fallbackSettingValue, int min, int max, BridgeIntOptionFormat options)
        {
            int step = options.Step > 1 ? options.Step : 1;
            string suf = options.Suffix ?? string.Empty;

            if (!IsActive)
            {
                string formatted = FormatIntStandalone(fallbackSettingValue, suf);
                listing.Label(FormatLabelValueStandalone(fallbackLabel, formatted), tooltip: string.IsNullOrEmpty(options.FallbackTooltip) ? null : options.FallbackTooltip);
                int raw = (int)Math.Round(listing.Slider(fallbackSettingValue, min, max));
                if (step > 1)
                    raw = min + (int)Math.Round((double)(raw - min) / step) * step;
                fallbackSettingValue = Math.Max(min, Math.Min(max, raw));
                return;
            }

            int standalone = fallbackSettingValue;
            if (fnDrawIntV12 != null)
                SafeCall(() => fnDrawIntV12(listing, optionId, standalone, min, max, step, suf));
            else
                SafeCall(() => fnDrawInt(listing, optionId, min, max, suf));
        }

        private static bool IsFrenchCulture()
        {
            string name = CultureInfo.CurrentCulture?.TwoLetterISOLanguageName;
            if (string.Equals(name, "fr", StringComparison.OrdinalIgnoreCase))
                return true;
            string rwLang = LanguageDatabase.activeLanguage?.folderName;
            return !string.IsNullOrEmpty(rwLang) && rwLang.IndexOf("French", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string FormatLabelValueStandalone(string label, string value)
        {
            return IsFrenchCulture() ? $"{label} : {value}" : $"{label}: {value}";
        }

        private static string FormatFloatStandalone(float value, BridgeFloatDisplayMode mode, string format, string suffix)
        {
            string fmt = string.IsNullOrEmpty(format) ? "0.#" : format;
            var culture = CultureInfo.CurrentCulture;
            bool fr = IsFrenchCulture();
            switch (mode)
            {
                case BridgeFloatDisplayMode.PercentRatio:
                    return (value * 100f).ToString(fmt, culture) + (fr ? " %" : "%");
                case BridgeFloatDisplayMode.PercentDirect:
                    return value.ToString(fmt, culture) + (fr ? " %" : "%");
                case BridgeFloatDisplayMode.Multiplier:
                    return value.ToString(fmt, culture) + (fr ? " ×" : "x");
                default:
                    if (string.Equals(suffix, "%", StringComparison.Ordinal))
                        return value.ToString(fmt, culture) + (fr ? " %" : "%");
                    return value.ToString(fmt, culture) + (suffix ?? string.Empty);
            }
        }

        private static string FormatIntStandalone(int value, string suffix)
        {
            string num = value.ToString(CultureInfo.CurrentCulture);
            if (string.Equals(suffix, "%", StringComparison.Ordinal))
                return num + (IsFrenchCulture() ? " %" : "%");
            return num + (suffix ?? string.Empty);
        }

        public static void SubscribeEffectiveOptionsChanged(Action callback)
        {
            if (callback == null) return;
            EnsureBound();
            if (status == BridgeStatus.NotYetInitialized)
            {
                queuedOptionListeners.Add(callback);
                return;
            }
            if (!IsActive) return;
            SafeCall(() => fnSubscribeOptionsChanged(callback));
        }

        private static void SafeCall(Action action)
        {
            try { action(); }
            catch (Exception ex) { Log.Warning($"[SpoilCheckBridge] Isolated call error: {ex.Message}"); }
        }

        private static T SafeCall<T>(Func<T> func, T fallback)
        {
            try { return func(); }
            catch (Exception ex)
            {
                Log.Warning($"[SpoilCheckBridge] Isolated call error: {ex.Message}");
                return fallback;
            }
        }
    }
}
