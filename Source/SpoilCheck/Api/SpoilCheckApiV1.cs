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
        public const int ApiMinorVersion = 0;

        public static bool IsReady => SpoilCheckMod.IsInitialized;

        public static bool RegisterSecret(SecretDefinition definition) => SecretRegistry.RegisterSecret(definition);

        public static bool RegisterOption(SecretOptionDefinition option) => SecretRegistry.RegisterOption(option);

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

        public static event Action OnEffectiveOptionsChanged
        {
            add => SecretOptionsEngine.OnEffectiveOptionsChanged += value;
            remove => SecretOptionsEngine.OnEffectiveOptionsChanged -= value;
        }
    }
}
