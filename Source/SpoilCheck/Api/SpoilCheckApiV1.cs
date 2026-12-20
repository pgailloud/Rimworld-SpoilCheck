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
    /// Strongly-typed public API v1 for mods that optionally reference SpoilCheck.dll.
    /// Zero-reference integrations should use PublicBridge/SpoilCheckBridge.cs, which binds against SpoilCheckAbiV1.
    /// </summary>
    public static class SpoilCheckApiV1
    {
        public const int ApiMajorVersion = 1;
        public const int ApiMinorVersion = 2;

        public static bool IsReady => SpoilCheckMod.IsInitialized;

        public static bool RegisterSecret(SecretDefinition definition) => SecretRegistry.RegisterSecret(definition);

        /// <summary>
        /// Additive API v1.1: configures whether an Attentive secret accumulates time across interruptions
        /// (true) or requires continuous uninterrupted observation (false, default).
        /// </summary>
        public static bool ConfigureSecretAttentiveMode(string secretId, bool cumulative)
        {
            var def = SecretRegistry.TryGetSecret(secretId);
            if (def == null) return false;
            def.AttentiveCumulative = cumulative;
            return true;
        }

        /// <summary>
        /// Additive API v1.1: registers a pure-visual rendering callback invoked during offscreen photography
        /// so custom off-Thing shaders/meshes appear in Polaroids without executing MapComponentUpdate() gameplay logic.
        /// </summary>
        public static void RegisterPhotoVisualDrawer(string modPackageId, Action<Map, CellRect> drawer) =>
            Photo.WaylithPhotoCapture.RegisterPhotoVisualDrawer(modPackageId, drawer);

        /// <summary>
        /// Additive API v1.2: configures optional OR-required mod dependencies (AnyRequiredMods) for a secret.
        /// </summary>
        public static bool ConfigureSecretAnyRequiredMods(string secretId, IEnumerable<string> anyRequiredModPackageIds) =>
            SecretRegistry.ConfigureSecretAnyRequiredMods(secretId, anyRequiredModPackageIds);

        /// <summary>
        /// Additive API v1.2: configures explicit mandatory AND prerequisite flags evaluated prior to ObservationFlags.
        /// </summary>
        public static bool ConfigureSecretPrerequisites(string secretId, ObservationFlags prerequisiteFlags) =>
            SecretRegistry.ConfigureSecretPrerequisites(secretId, prerequisiteFlags);

        /// <summary>
        /// Additive API v1.2 diagnostic: returns the count of currently open observation opportunities
        /// (all mods when modPackageId is null/empty, or filtered by owner mod packageId).
        /// </summary>
        public static int GetActiveOpportunityCount(string modPackageId = null) =>
            ObservationManager.GetActiveOpportunityCount(modPackageId);

        /// <summary>
        /// Additive API v1.2 diagnostic: returns distinct secret IDs currently having open observation opportunities.
        /// </summary>
        public static string[] GetActiveOpportunitySecretIds(string modPackageId = null) =>
            ObservationManager.GetActiveOpportunitySecretIds(modPackageId);

        public static bool RegisterOption(SecretOptionDefinition option) => SecretRegistry.RegisterOption(option);

        /// <summary>
        /// Additive API v1.2: configures optional declared range, step, and float display mode for a secret option.
        /// </summary>
        public static bool ConfigureOptionMetadata(string optionId, bool hasRange, float min, float max, float step, FloatDisplayMode displayMode) =>
            SecretOptionsEngine.ConfigureOptionMetadata(optionId, hasRange, min, max, step, displayMode);

        /// <summary>
        /// Additive API v1.2: sets a secret option value ONLY when already unlocked in the active profile,
        /// strictly enforcing declared ValueType, range bounds, and step.
        /// </summary>
        public static bool SetUnlockedOptionValue<T>(string optionId, T value) =>
            SecretOptionsEngine.TrySetUnlockedValue(optionId, value);

        public static bool SetUnlockedBool(string optionId, bool value) => SecretOptionsEngine.TrySetUnlockedValue(optionId, value);
        public static bool SetUnlockedInt(string optionId, int value) => SecretOptionsEngine.TrySetUnlockedValue(optionId, value);
        public static bool SetUnlockedFloat(string optionId, float value) => SecretOptionsEngine.TrySetUnlockedValue(optionId, value);
        public static bool SetUnlockedString(string optionId, string value) => SecretOptionsEngine.TrySetUnlockedValue(optionId, value);

        /// <summary>
        /// Additive API v1.2: resets a single unlocked option to mod default in the active profile.
        /// </summary>
        public static bool ResetUnlockedOption(string optionId) => SecretOptionsEngine.ResetUnlockedOption(optionId);

        /// <summary>
        /// Additive API v1.2: resets all already-unlocked secret options of a mod to mod defaults in the active profile.
        /// Never alters locked options, other profiles, or standalone settings.
        /// </summary>
        public static int ResetUnlockedOptionsForMod(string modPackageId) => SecretOptionsEngine.ResetUnlockedOptionsForMod(modPackageId);

        public static void ReportStandaloneOptionValue(string optionId, string serializedStandaloneValue) =>
            SecretOptionsEngine.ReportStandaloneOptionValue(optionId, serializedStandaloneValue);

        public static bool TryImportStandaloneOption(string optionId, string serializedStandaloneValue = null) =>
            SecretOptionsEngine.TryImportStandaloneOption(optionId, serializedStandaloneValue);

        public static int ImportUnlockedStandaloneOptionsForMod(string modPackageId) =>
            SecretOptionsEngine.ImportUnlockedStandaloneOptionsForMod(modPackageId);

        public static bool NotifyInstant(string secretId, OpportunityContext context) => ObservationManager.NotifyInstant(secretId, context);

        public static long OpenOpportunity(string secretId, OpportunityContext context) => ObservationManager.OpenOpportunity(secretId, context);

        public static void UpdateOpportunity(long handle, OpportunityContext context) => ObservationManager.UpdateOpportunity(handle, context);

        public static void CloseOpportunity(long handle) => ObservationManager.CloseOpportunity(handle);

        public static void CancelOpportunity(long handle) => ObservationManager.CancelOpportunity(handle);

        public static SecretDisplayState GetSecretState(string secretId)
        {
            var profile = ProfileManager.ActiveGameplayProfile;
            return profile?.GetDisplayState(secretId) ?? SecretDisplayState.Hidden;
        }

        public static T GetEffectiveOptionValue<T>(string optionId, T modDefault) => SecretOptionsEngine.GetEffectiveValue(optionId, modDefault);

        public static bool IsOptionUnlocked(string optionId) => SecretOptionsEngine.IsOptionUnlocked(optionId);

        public static void DrawModSecretOptionsHeader(Listing_Standard listing, string modPackageId) =>
            SecretOptionsEngine.DrawModSecretOptionsHeader(listing, modPackageId);

        public static void DrawBoolSecretOption(Listing_Standard listing, string optionId) =>
            SecretOptionsEngine.DrawBoolSecretOption(listing, optionId);

        public static void DrawFloatSecretOption(Listing_Standard listing, string optionId, float min, float max, string format = "0.#", string suffix = "") =>
            SecretOptionsEngine.DrawFloatSecretOption(listing, optionId, min, max, format, suffix);

        public static void DrawIntSecretOption(Listing_Standard listing, string optionId, int min, int max, string suffix = "") =>
            SecretOptionsEngine.DrawIntSecretOption(listing, optionId, min, max, suffix);

        public static void DrawBoolSecretOptionV12(Listing_Standard listing, string optionId, bool standaloneValue) =>
            SecretOptionsEngine.DrawBoolSecretOptionV12(listing, optionId, standaloneValue);

        public static void DrawFloatSecretOptionV12(Listing_Standard listing, string optionId, float standaloneValue, float min, float max, float step, FloatDisplayMode displayMode, string format = "0.#", string suffix = "") =>
            SecretOptionsEngine.DrawFloatSecretOptionV12(listing, optionId, standaloneValue, min, max, step, displayMode, format, suffix);

        public static void DrawIntSecretOptionV12(Listing_Standard listing, string optionId, int standaloneValue, int min, int max, int step, string suffix = "") =>
            SecretOptionsEngine.DrawIntSecretOptionV12(listing, optionId, standaloneValue, min, max, step, suffix);

        public static event Action OnEffectiveOptionsChanged
        {
            add => SecretOptionsEngine.OnEffectiveOptionsChanged += value;
            remove => SecretOptionsEngine.OnEffectiveOptionsChanged -= value;
        }
    }
}
