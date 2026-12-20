using System;
using System.Collections.Generic;
using SpoilCheck.Core;
using SpoilCheck.Observation;
using SpoilCheck.Options;
using SpoilCheck.Profiles;
using Verse;

namespace SpoilCheck.Api
{
    /// <summary>
    /// Primitive-only cross-assembly ABI v1 invoked via reflection by PublicBridge/SpoilCheckBridge.cs.
    /// Every parameter and return type is strictly a BCL primitive or shared RimWorld/Unity type so independent mod
    /// assemblies NEVER need a compile-time reference to SpoilCheck.dll and NEVER suffer type-identity mismatches.
    /// Every entry point isolates exceptions per caller mod so a faulty integration never disrupts other mods.
    /// </summary>
    public static class SpoilCheckAbiV1
    {
        public static int GetApiMajorVersion() => SpoilCheckApiV1.ApiMajorVersion;
        public static int GetApiMinorVersion() => SpoilCheckApiV1.ApiMinorVersion;
        public static bool IsReady() => SpoilCheckApiV1.IsReady;

        public static bool RegisterSecret(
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
            string[] linkedOptionIds)
        {
            try
            {
                var def = new SecretDefinition
                {
                    Id = id,
                    Category = Enum.IsDefined(typeof(SecretCategory), categoryInt) ? (SecretCategory)categoryInt : SecretCategory.Discovery,
                    OwnerModPackageId = ownerModPackageId,
                    OwnerModName = ownerModName,
                    RelatedModPackageIds = relatedModPackageIds != null ? new List<string>(relatedModPackageIds) : new List<string>(),
                    RequiredModPackageIds = requiredModPackageIds != null ? new List<string>(requiredModPackageIds) : new List<string>(),
                    TitleKey = titleKey,
                    HintKey = hintKey,
                    RevealKey = revealKey,
                    FallbackTitle = fallbackTitle,
                    FallbackHint = fallbackHint,
                    FallbackReveal = fallbackReveal,
                    ObservationFlags = (ObservationFlags)observationFlagsInt,
                    CombineMode = combineModeInt == 1 ? ConditionCombineMode.AnyOf : ConditionCombineMode.AllOf,
                    ObservationLevel = Enum.IsDefined(typeof(ObservationLevel), observationLevelInt) ? (ObservationLevel)observationLevelInt : ObservationLevel.Normal,
                    AttentiveDurationSeconds = attentiveDurationSeconds,
                    ObservableAfterAction = observableAfterAction,
                    AllowMissedOpportunityLetter = allowMissedOpportunityLetter,
                    LinkedOptionIds = linkedOptionIds != null ? new List<string>(linkedOptionIds) : new List<string>()
                };
                return SecretRegistry.RegisterSecret(def);
            }
            catch (Exception ex)
            {
                Log.Error($"[SpoilCheck.ABI] Isolated error in RegisterSecret('{id}'): {ex}");
                return false;
            }
        }

        public static bool RegisterOption(
            string optionId,
            string modPackageId,
            string labelKey,
            string tooltipKey,
            string fallbackLabel,
            string fallbackTooltip,
            int valueTypeCode,
            string serializedDefault,
            string[] requiredSecretIds)
        {
            try
            {
                Type valueType;
                object parsedDefault;
                switch (valueTypeCode)
                {
                    case 0: // bool
                        valueType = typeof(bool);
                        parsedDefault = SecretOptionsEngine.TryDeserialize<bool>(serializedDefault, out var b) && b;
                        break;
                    case 1: // int
                        valueType = typeof(int);
                        parsedDefault = SecretOptionsEngine.TryDeserialize<int>(serializedDefault, out var i) ? i : 0;
                        break;
                    case 2: // float
                        valueType = typeof(float);
                        parsedDefault = SecretOptionsEngine.TryDeserialize<float>(serializedDefault, out var f) ? f : 0f;
                        break;
                    default: // string
                        valueType = typeof(string);
                        parsedDefault = serializedDefault ?? string.Empty;
                        break;
                }

                var opt = new SecretOptionDefinition
                {
                    OptionId = optionId,
                    ModPackageId = modPackageId,
                    LabelKey = labelKey,
                    TooltipKey = tooltipKey,
                    FallbackLabel = fallbackLabel,
                    FallbackTooltip = fallbackTooltip,
                    ValueType = valueType,
                    DefaultValue = parsedDefault,
                    RequiredSecretIds = requiredSecretIds != null ? new List<string>(requiredSecretIds) : new List<string>()
                };
                return SecretRegistry.RegisterOption(opt);
            }
            catch (Exception ex)
            {
                Log.Error($"[SpoilCheck.ABI] Isolated error in RegisterOption('{optionId}'): {ex}");
                return false;
            }
        }

        public static bool NotifyInstant(
            string secretId,
            Map map,
            IntVec3 focusCell,
            List<Thing> subjects,
            float framingRadiusCells,
            Func<bool> customPredicate,
            bool hideLocationInLetter)
        {
            try
            {
                var ctx = BuildContext(map, focusCell, subjects, framingRadiusCells, customPredicate, hideLocationInLetter);
                return ObservationManager.NotifyInstant(secretId, ctx);
            }
            catch (Exception ex)
            {
                Log.Error($"[SpoilCheck.ABI] Isolated error in NotifyInstant('{secretId}'): {ex}");
                return false;
            }
        }

        public static long OpenOpportunity(
            string secretId,
            Map map,
            IntVec3 focusCell,
            List<Thing> subjects,
            float framingRadiusCells,
            Func<bool> customPredicate,
            bool hideLocationInLetter)
        {
            try
            {
                var ctx = BuildContext(map, focusCell, subjects, framingRadiusCells, customPredicate, hideLocationInLetter);
                return ObservationManager.OpenOpportunity(secretId, ctx);
            }
            catch (Exception ex)
            {
                Log.Error($"[SpoilCheck.ABI] Isolated error in OpenOpportunity('{secretId}'): {ex}");
                return 0;
            }
        }

        public static void UpdateOpportunity(
            long handle,
            Map map,
            IntVec3 focusCell,
            List<Thing> subjects,
            float framingRadiusCells,
            Func<bool> customPredicate,
            bool hideLocationInLetter)
        {
            try
            {
                var ctx = BuildContext(map, focusCell, subjects, framingRadiusCells, customPredicate, hideLocationInLetter);
                ObservationManager.UpdateOpportunity(handle, ctx);
            }
            catch (Exception ex)
            {
                Log.Error($"[SpoilCheck.ABI] Isolated error in UpdateOpportunity({handle}): {ex}");
            }
        }

        public static void CloseOpportunity(long handle)
        {
            try { ObservationManager.CloseOpportunity(handle); }
            catch (Exception ex) { Log.Error($"[SpoilCheck.ABI] Isolated error in CloseOpportunity({handle}): {ex}"); }
        }

        public static void CancelOpportunity(long handle)
        {
            try { ObservationManager.CancelOpportunity(handle); }
            catch (Exception ex) { Log.Error($"[SpoilCheck.ABI] Isolated error in CancelOpportunity({handle}): {ex}"); }
        }

        public static int GetSecretState(string secretId)
        {
            try
            {
                var profile = ProfileManager.ActiveGameplayProfile;
                return (int)(profile?.GetDisplayState(secretId) ?? SecretDisplayState.Hidden);
            }
            catch (Exception ex)
            {
                Log.Error($"[SpoilCheck.ABI] Isolated error in GetSecretState('{secretId}'): {ex}");
                return 0;
            }
        }

        public static bool IsOptionUnlocked(string optionId)
        {
            try { return SecretOptionsEngine.IsOptionUnlocked(optionId); }
            catch (Exception ex)
            {
                Log.Error($"[SpoilCheck.ABI] Isolated error in IsOptionUnlocked('{optionId}'): {ex}");
                return false;
            }
        }

        public static bool GetEffectiveBool(string optionId, bool modDefault)
        {
            try { return SecretOptionsEngine.GetEffectiveValue(optionId, modDefault); }
            catch (Exception ex)
            {
                Log.Error($"[SpoilCheck.ABI] Isolated error in GetEffectiveBool('{optionId}'): {ex}");
                return modDefault;
            }
        }

        public static int GetEffectiveInt(string optionId, int modDefault)
        {
            try { return SecretOptionsEngine.GetEffectiveValue(optionId, modDefault); }
            catch (Exception ex)
            {
                Log.Error($"[SpoilCheck.ABI] Isolated error in GetEffectiveInt('{optionId}'): {ex}");
                return modDefault;
            }
        }

        public static float GetEffectiveFloat(string optionId, float modDefault)
        {
            try { return SecretOptionsEngine.GetEffectiveValue(optionId, modDefault); }
            catch (Exception ex)
            {
                Log.Error($"[SpoilCheck.ABI] Isolated error in GetEffectiveFloat('{optionId}'): {ex}");
                return modDefault;
            }
        }

        public static string GetEffectiveString(string optionId, string modDefault)
        {
            try { return SecretOptionsEngine.GetEffectiveValue(optionId, modDefault); }
            catch (Exception ex)
            {
                Log.Error($"[SpoilCheck.ABI] Isolated error in GetEffectiveString('{optionId}'): {ex}");
                return modDefault;
            }
        }

        public static void DrawModSecretOptionsHeader(Listing_Standard listing, string modPackageId)
        {
            try { SecretOptionsEngine.DrawModSecretOptionsHeader(listing, modPackageId); }
            catch (Exception ex) { Log.Error($"[SpoilCheck.ABI] Isolated error in DrawModSecretOptionsHeader('{modPackageId}'): {ex}"); }
        }

        public static void DrawBoolSecretOption(Listing_Standard listing, string optionId)
        {
            try { SecretOptionsEngine.DrawBoolSecretOption(listing, optionId); }
            catch (Exception ex) { Log.Error($"[SpoilCheck.ABI] Isolated error in DrawBoolSecretOption('{optionId}'): {ex}"); }
        }

        public static void DrawFloatSecretOption(Listing_Standard listing, string optionId, float min, float max, string format, string suffix)
        {
            try { SecretOptionsEngine.DrawFloatSecretOption(listing, optionId, min, max, format ?? "0.#", suffix ?? ""); }
            catch (Exception ex) { Log.Error($"[SpoilCheck.ABI] Isolated error in DrawFloatSecretOption('{optionId}'): {ex}"); }
        }

        public static void DrawIntSecretOption(Listing_Standard listing, string optionId, int min, int max, string suffix)
        {
            try { SecretOptionsEngine.DrawIntSecretOption(listing, optionId, min, max, suffix ?? ""); }
            catch (Exception ex) { Log.Error($"[SpoilCheck.ABI] Isolated error in DrawIntSecretOption('{optionId}'): {ex}"); }
        }

        public static void SubscribeEffectiveOptionsChanged(Action callback)
        {
            if (callback == null) return;
            SecretOptionsEngine.OnEffectiveOptionsChanged += () =>
            {
                try { callback(); }
                catch (Exception ex) { Log.Error($"[SpoilCheck.ABI] Isolated error in OnEffectiveOptionsChanged subscriber: {ex}"); }
            };
        }

        // Additive ABI v1.1 entry points (strictly backwards-compatible with v1.0 bridges)
        public static bool ConfigureSecretAttentiveMode(string secretId, bool cumulative)
        {
            try { return SpoilCheckApiV1.ConfigureSecretAttentiveMode(secretId, cumulative); }
            catch (Exception ex)
            {
                Log.Error($"[SpoilCheck.ABI] Isolated error in ConfigureSecretAttentiveMode('{secretId}'): {ex}");
                return false;
            }
        }

        public static void RegisterPhotoVisualDrawer(string modPackageId, Action<Map, CellRect> drawer)
        {
            try { Photo.WaylithPhotoCapture.RegisterPhotoVisualDrawer(modPackageId, drawer); }
            catch (Exception ex)
            {
                Log.Error($"[SpoilCheck.ABI] Isolated error in RegisterPhotoVisualDrawer('{modPackageId}'): {ex}");
            }
        }

        // Additive ABI v1.2 entry points (strictly backwards-compatible with v1.0 / v1.1 bridges)
        public static bool ConfigureOptionMetadata(string optionId, bool hasRange, float min, float max, float step, int floatDisplayModeInt)
        {
            try
            {
                var mode = Enum.IsDefined(typeof(FloatDisplayMode), floatDisplayModeInt)
                    ? (FloatDisplayMode)floatDisplayModeInt
                    : FloatDisplayMode.Raw;
                return SecretOptionsEngine.ConfigureOptionMetadata(optionId, hasRange, min, max, step, mode);
            }
            catch (Exception ex)
            {
                Log.Error($"[SpoilCheck.ABI] Isolated error in ConfigureOptionMetadata('{optionId}'): {ex}");
                return false;
            }
        }

        public static bool SetUnlockedBool(string optionId, bool value)
        {
            try { return SecretOptionsEngine.TrySetUnlockedValue(optionId, value); }
            catch (Exception ex)
            {
                Log.Error($"[SpoilCheck.ABI] Isolated error in SetUnlockedBool('{optionId}'): {ex}");
                return false;
            }
        }

        public static bool SetUnlockedInt(string optionId, int value)
        {
            try { return SecretOptionsEngine.TrySetUnlockedValue(optionId, value); }
            catch (Exception ex)
            {
                Log.Error($"[SpoilCheck.ABI] Isolated error in SetUnlockedInt('{optionId}'): {ex}");
                return false;
            }
        }

        public static bool SetUnlockedFloat(string optionId, float value)
        {
            try { return SecretOptionsEngine.TrySetUnlockedValue(optionId, value); }
            catch (Exception ex)
            {
                Log.Error($"[SpoilCheck.ABI] Isolated error in SetUnlockedFloat('{optionId}'): {ex}");
                return false;
            }
        }

        public static bool SetUnlockedString(string optionId, string value)
        {
            try { return SecretOptionsEngine.TrySetUnlockedValue(optionId, value); }
            catch (Exception ex)
            {
                Log.Error($"[SpoilCheck.ABI] Isolated error in SetUnlockedString('{optionId}'): {ex}");
                return false;
            }
        }

        public static bool ResetUnlockedOption(string optionId)
        {
            try { return SecretOptionsEngine.ResetUnlockedOption(optionId); }
            catch (Exception ex)
            {
                Log.Error($"[SpoilCheck.ABI] Isolated error in ResetUnlockedOption('{optionId}'): {ex}");
                return false;
            }
        }

        public static int ResetUnlockedOptionsForMod(string modPackageId)
        {
            try { return SecretOptionsEngine.ResetUnlockedOptionsForMod(modPackageId); }
            catch (Exception ex)
            {
                Log.Error($"[SpoilCheck.ABI] Isolated error in ResetUnlockedOptionsForMod('{modPackageId}'): {ex}");
                return 0;
            }
        }

        public static void ReportStandaloneOptionValue(string optionId, string serializedStandaloneValue)
        {
            try { SecretOptionsEngine.ReportStandaloneOptionValue(optionId, serializedStandaloneValue); }
            catch (Exception ex)
            {
                Log.Error($"[SpoilCheck.ABI] Isolated error in ReportStandaloneOptionValue('{optionId}'): {ex}");
            }
        }

        public static bool TryImportStandaloneOption(string optionId, string serializedStandaloneValue)
        {
            try { return SecretOptionsEngine.TryImportStandaloneOption(optionId, serializedStandaloneValue); }
            catch (Exception ex)
            {
                Log.Error($"[SpoilCheck.ABI] Isolated error in TryImportStandaloneOption('{optionId}'): {ex}");
                return false;
            }
        }

        public static int ImportUnlockedStandaloneOptionsForMod(string modPackageId)
        {
            try { return SecretOptionsEngine.ImportUnlockedStandaloneOptionsForMod(modPackageId); }
            catch (Exception ex)
            {
                Log.Error($"[SpoilCheck.ABI] Isolated error in ImportUnlockedStandaloneOptionsForMod('{modPackageId}'): {ex}");
                return 0;
            }
        }

        public static void DrawBoolSecretOptionV12(Listing_Standard listing, string optionId, bool standaloneValue)
        {
            try { SecretOptionsEngine.DrawBoolSecretOptionV12(listing, optionId, standaloneValue); }
            catch (Exception ex) { Log.Error($"[SpoilCheck.ABI] Isolated error in DrawBoolSecretOptionV12('{optionId}'): {ex}"); }
        }

        public static void DrawFloatSecretOptionV12(Listing_Standard listing, string optionId, float standaloneValue, float min, float max, float step, int displayModeInt, string format, string suffix)
        {
            try
            {
                bool hasExplicitMode = displayModeInt >= 0 && Enum.IsDefined(typeof(FloatDisplayMode), displayModeInt);
                var mode = hasExplicitMode ? (FloatDisplayMode)displayModeInt : FloatDisplayMode.Raw;
                SecretOptionsEngine.DrawFloatSecretOptionV12(listing, optionId, standaloneValue, min, max, step, hasExplicitMode, mode, format ?? "0.#", suffix ?? "");
            }
            catch (Exception ex) { Log.Error($"[SpoilCheck.ABI] Isolated error in DrawFloatSecretOptionV12('{optionId}'): {ex}"); }
        }

        public static void DrawIntSecretOptionV12(Listing_Standard listing, string optionId, int standaloneValue, int min, int max, int step, string suffix)
        {
            try { SecretOptionsEngine.DrawIntSecretOptionV12(listing, optionId, standaloneValue, min, max, step, suffix ?? ""); }
            catch (Exception ex) { Log.Error($"[SpoilCheck.ABI] Isolated error in DrawIntSecretOptionV12('{optionId}'): {ex}"); }
        }

        public static bool RegisterSecretV12(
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
            string[] linkedOptionIds)
        {
            try
            {
                var def = new SecretDefinition
                {
                    Id = id,
                    Category = Enum.IsDefined(typeof(SecretCategory), categoryInt) ? (SecretCategory)categoryInt : SecretCategory.Discovery,
                    OwnerModPackageId = ownerModPackageId,
                    OwnerModName = ownerModName,
                    RelatedModPackageIds = relatedModPackageIds != null ? new List<string>(relatedModPackageIds) : new List<string>(),
                    RequiredModPackageIds = requiredModPackageIds != null ? new List<string>(requiredModPackageIds) : new List<string>(),
                    AnyRequiredModPackageIds = anyRequiredModPackageIds != null ? new List<string>(anyRequiredModPackageIds) : new List<string>(),
                    TitleKey = titleKey,
                    HintKey = hintKey,
                    RevealKey = revealKey,
                    FallbackTitle = fallbackTitle,
                    FallbackHint = fallbackHint,
                    FallbackReveal = fallbackReveal,
                    PrerequisiteFlags = (ObservationFlags)prerequisiteFlagsInt,
                    ObservationFlags = (ObservationFlags)observationFlagsInt,
                    CombineMode = combineModeInt == 1 ? ConditionCombineMode.AnyOf : ConditionCombineMode.AllOf,
                    ObservationLevel = Enum.IsDefined(typeof(ObservationLevel), observationLevelInt) ? (ObservationLevel)observationLevelInt : ObservationLevel.Normal,
                    AttentiveDurationSeconds = attentiveDurationSeconds,
                    AttentiveCumulative = attentiveCumulative,
                    ObservableAfterAction = observableAfterAction,
                    AllowMissedOpportunityLetter = allowMissedOpportunityLetter,
                    LinkedOptionIds = linkedOptionIds != null ? new List<string>(linkedOptionIds) : new List<string>()
                };
                return SecretRegistry.RegisterSecret(def);
            }
            catch (Exception ex)
            {
                Log.Error($"[SpoilCheck.ABI] Isolated error in RegisterSecretV12('{id}'): {ex}");
                return false;
            }
        }

        public static bool ConfigureSecretAnyRequiredMods(string secretId, string[] anyRequiredModPackageIds)
        {
            try { return SecretRegistry.ConfigureSecretAnyRequiredMods(secretId, anyRequiredModPackageIds); }
            catch (Exception ex)
            {
                Log.Error($"[SpoilCheck.ABI] Isolated error in ConfigureSecretAnyRequiredMods('{secretId}'): {ex}");
                return false;
            }
        }

        public static bool ConfigureSecretPrerequisites(string secretId, int prerequisiteFlagsInt)
        {
            try { return SecretRegistry.ConfigureSecretPrerequisites(secretId, (ObservationFlags)prerequisiteFlagsInt); }
            catch (Exception ex)
            {
                Log.Error($"[SpoilCheck.ABI] Isolated error in ConfigureSecretPrerequisites('{secretId}'): {ex}");
                return false;
            }
        }

        public static int GetActiveOpportunityCount(string modPackageId)
        {
            try { return ObservationManager.GetActiveOpportunityCount(modPackageId); }
            catch (Exception ex)
            {
                Log.Error($"[SpoilCheck.ABI] Isolated error in GetActiveOpportunityCount('{modPackageId}'): {ex}");
                return 0;
            }
        }

        public static string[] GetActiveOpportunitySecretIds(string modPackageId)
        {
            try { return ObservationManager.GetActiveOpportunitySecretIds(modPackageId); }
            catch (Exception ex)
            {
                Log.Error($"[SpoilCheck.ABI] Isolated error in GetActiveOpportunitySecretIds('{modPackageId}'): {ex}");
                return Array.Empty<string>();
            }
        }

        private static OpportunityContext BuildContext(
            Map map,
            IntVec3 focusCell,
            List<Thing> subjects,
            float framingRadiusCells,
            Func<bool> customPredicate,
            bool hideLocationInLetter)
        {
            return new OpportunityContext
            {
                Map = map,
                FocusCell = focusCell,
                Subjects = subjects != null ? new List<Thing>(subjects) : new List<Thing>(),
                FramingRadiusCells = framingRadiusCells > 0.1f ? framingRadiusCells : 4.5f,
                CustomPredicate = customPredicate,
                HideLocationInLetter = hideLocationInLetter
            };
        }
    }
}
