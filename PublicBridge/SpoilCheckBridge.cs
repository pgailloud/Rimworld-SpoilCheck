// ============================================================================
// SpoilCheckBridge.cs — Public Zero-Reference Integration Bridge (ABI v1.0 / v1.1)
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

    public sealed class BridgeSecretRegistration
    {
        public string Id;
        public BridgeSecretCategory Category = BridgeSecretCategory.Discovery;
        public string OwnerModPackageId;
        public string OwnerModName;
        public string[] RelatedModPackageIds;
        public string[] RequiredModPackageIds;
        public string TitleKey;
        public string HintKey;
        public string RevealKey;
        public string FallbackTitle;
        public string FallbackHint;
        public string FallbackReveal;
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
        public const int ExpectedAbiMajorVersion = 1;
        public const int MinAbiMinorVersion = 0;

        private static BridgeStatus status = BridgeStatus.NotYetBound;
        private static bool flushScheduled;
        private static bool notInstalledRecheckDone;
        private static bool loggedIncompatible;
        private static Type cachedAbiType;

        // Diagnostic counter to verify zero repeated AppDomain assembly scans when Spoil Check is absent
        public static int AssemblyScanCount { get; private set; }

        private static readonly List<BridgeSecretRegistration> queuedSecrets = new List<BridgeSecretRegistration>();
        private static readonly List<BridgeOptionRegistration> queuedOptions = new List<BridgeOptionRegistration>();
        private static readonly List<Action> queuedOptionListeners = new List<Action>();
        private static readonly List<KeyValuePair<string, bool>> queuedAttentiveModes = new List<KeyValuePair<string, bool>>();
        private static readonly List<KeyValuePair<string, Action<Map, CellRect>>> queuedVisualDrawers = new List<KeyValuePair<string, Action<Map, CellRect>>>();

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
                    FlushQueuedRegistrations();
                }
                catch (Exception ex)
                {
                    status = BridgeStatus.Faulted;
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
                var mMajor = abiType.GetMethod("GetApiMajorVersion", BindingFlags.Public | BindingFlags.Static);
                var mMinor = abiType.GetMethod("GetApiMinorVersion", BindingFlags.Public | BindingFlags.Static);
                var mReady = abiType.GetMethod("IsReady", BindingFlags.Public | BindingFlags.Static);
                if (mMajor == null || mMinor == null || mReady == null)
                {
                    MarkIncompatible("SpoilCheckAbiV1 missing version handshake methods.");
                    return;
                }

                int major = (int)mMajor.Invoke(null, null);
                int minor = (int)mMinor.Invoke(null, null);
                if (major != ExpectedAbiMajorVersion || minor < MinAbiMinorVersion)
                {
                    MarkIncompatible($"SpoilCheck ABI v{major}.{minor} is incompatible with bridge expectation v{ExpectedAbiMajorVersion}.{MinAbiMinorVersion}+.");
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
                FlushQueuedRegistrations();
            }
            catch (Exception ex)
            {
                status = BridgeStatus.Faulted;
                Log.Warning($"[SpoilCheckBridge] Binding failed safely; continuing without Spoil Check integration: {ex.Message}");
            }
        }

        private static Type FindAbiType()
        {
            AssemblyScanCount++;
            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                var asm = assemblies[i];
                if (asm == null) continue;
                var name = asm.GetName().Name;
                if (!string.Equals(name, "SpoilCheck", StringComparison.OrdinalIgnoreCase))
                    continue;
                return asm.GetType("SpoilCheck.Api.SpoilCheckAbiV1", throwOnError: false);
            }
            return null;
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

            for (int i = 0; i < queuedOptions.Count; i++)
                InvokeRegisterOption(queuedOptions[i]);
            queuedOptions.Clear();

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
            return SafeCall(() => fnRegisterOption(
                o.OptionId,
                o.ModPackageId,
                o.LabelKey,
                o.TooltipKey,
                o.FallbackLabel,
                o.FallbackTooltip,
                o.ValueTypeCode,
                o.SerializedDefault,
                o.RequiredSecretIds), false);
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
            SafeCall(() => fnDrawBool(listing, optionId));
        }

        public static void DrawFloatSecretOption(Listing_Standard listing, string optionId, string fallbackLabel, ref float fallbackSettingValue, float min, float max, string format = "0.#", string suffix = "")
        {
            if (!IsActive)
            {
                listing.Label($"{fallbackLabel}: {fallbackSettingValue.ToString(format, CultureInfo.InvariantCulture)}{suffix}");
                fallbackSettingValue = listing.Slider(fallbackSettingValue, min, max);
                return;
            }
            SafeCall(() => fnDrawFloat(listing, optionId, min, max, format, suffix));
        }

        public static void DrawIntSecretOption(Listing_Standard listing, string optionId, string fallbackLabel, ref int fallbackSettingValue, int min, int max, string suffix = "")
        {
            if (!IsActive)
            {
                listing.Label($"{fallbackLabel}: {fallbackSettingValue}{suffix}");
                fallbackSettingValue = (int)Math.Round(listing.Slider(fallbackSettingValue, min, max));
                return;
            }
            SafeCall(() => fnDrawInt(listing, optionId, min, max, suffix));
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
