// ============================================================================
// T9 — Public Documentation & Bridge API Conformance Compile Test (ABI v1.1)
//
// Compiles exclusively against PublicBridge/SpoilCheckBridge.cs (NO reference
// to SpoilCheck.dll) with TreatWarningsAsErrors=true. Every signature, enum,
// property, optional parameter, and return type documented in Docs/fr/ and
// Docs/en/ is verified here via both exact delegate binding and call sites.
// Keep this file updated on every future public API evolution.
// ============================================================================
using System;
using System.Collections.Generic;
using SpoilCheck.Bridge;
using Verse;

namespace SpoilCheck.Tests.PublicBridgeDocConformance
{
    public static class PublicApiConformanceChecks
    {
        private delegate void DrawBoolDelegate(Listing_Standard listing, string optionId, string fallbackLabel, ref bool fallbackSettingValue, string fallbackTooltip);
        private delegate void DrawFloatDelegate(Listing_Standard listing, string optionId, string fallbackLabel, ref float fallbackSettingValue, float min, float max, string format, string suffix);
        private delegate void DrawIntDelegate(Listing_Standard listing, string optionId, string fallbackLabel, ref int fallbackSettingValue, int min, int max, string suffix);
        private delegate BridgeStatus ProbeAbiDelegate(Type abiType, out string diagnostic);

        public static void VerifyAllDocumentedSignaturesAndExamples(Map map, Pawn pawn, Listing_Standard listing)
        {
            // 1. Constants, diagnostics & status enum (Docs: API_Reference §1)
            int expectedMajor = SpoilCheckBridge.ExpectedAbiMajorVersion;
            int minMinor = SpoilCheckBridge.MinAbiMinorVersion;
            int scanCount = SpoilCheckBridge.AssemblyScanCount;
            BridgeStatus status = SpoilCheckBridge.Status;
            bool active = SpoilCheckBridge.IsActive;
            SpoilCheckBridge.EnsureBound();

            ProbeAbiDelegate probeSig = SpoilCheckBridge.ProbeAbiTypeCompatibility;
            BridgeStatus probed = probeSig(typeof(object), out string diagnostic);
            _ = expectedMajor + minMinor + scanCount + (active ? 1 : 0) + (int)status + (int)probed + (diagnostic?.Length ?? 0);

            BridgeStatus[] allStatuses =
            {
                BridgeStatus.NotYetBound,
                BridgeStatus.Active,
                BridgeStatus.NotInstalled,
                BridgeStatus.NotYetInitialized,
                BridgeStatus.IncompatibleVersion,
                BridgeStatus.Faulted
            };
            _ = allStatuses.Length;

            // 2. Public bridge enums (Docs: API_Reference §2)
            BridgeSecretCategory[] allCategories =
            {
                BridgeSecretCategory.Discovery,
                BridgeSecretCategory.Exploit,
                BridgeSecretCategory.Interaction
            };
            BridgeObservationFlags allFlags =
                BridgeObservationFlags.None |
                BridgeObservationFlags.Systematic |
                BridgeObservationFlags.UnfoggedZone |
                BridgeObservationFlags.ColonistInvolved |
                BridgeObservationFlags.ColonyWitness |
                BridgeObservationFlags.DirectObservation |
                BridgeObservationFlags.Inspection |
                BridgeObservationFlags.CustomPredicate;
            BridgeConditionCombineMode[] allCombines =
            {
                BridgeConditionCombineMode.AllOf,
                BridgeConditionCombineMode.AnyOf
            };
            BridgeObservationLevel[] allLevels =
            {
                BridgeObservationLevel.Panoramic,
                BridgeObservationLevel.Normal,
                BridgeObservationLevel.Close,
                BridgeObservationLevel.Attentive,
                BridgeObservationLevel.Inspection
            };
            BridgeSecretState[] allStates =
            {
                BridgeSecretState.Hidden,
                BridgeSecretState.HintObtained,
                BridgeSecretState.Discovered,
                BridgeSecretState.Spoiled,
                BridgeSecretState.SpoiledAndEncountered
            };
            _ = allCategories.Length + (int)allFlags + allCombines.Length + allLevels.Length + allStates.Length;

            // 3. Exact method-group signature locks (v1.0 + v1.1 SC-06 & SC-07)
            Func<BridgeSecretRegistration, bool> sigRegisterSecret = SpoilCheckBridge.RegisterSecret;
            Func<BridgeOptionRegistration, bool> sigRegisterOption = SpoilCheckBridge.RegisterOption;
            Func<string, bool, bool> sigConfigureAttentive = SpoilCheckBridge.ConfigureSecretAttentiveMode;          // SC-06
            Action<string, Action<Map, CellRect>> sigRegisterDrawer = SpoilCheckBridge.RegisterPhotoVisualDrawer;  // SC-07 (void)

            Func<string, BridgeOpportunityContext, bool> sigNotifyInstant = SpoilCheckBridge.NotifyInstant;
            Func<string, BridgeOpportunityContext, long> sigOpenOpportunity = SpoilCheckBridge.OpenOpportunity;
            Action<long, BridgeOpportunityContext> sigUpdateOpportunity = SpoilCheckBridge.UpdateOpportunity;
            Action<long> sigCloseOpportunity = SpoilCheckBridge.CloseOpportunity;
            Action<long> sigCancelOpportunity = SpoilCheckBridge.CancelOpportunity;

            Func<string, BridgeSecretState> sigGetSecretState = SpoilCheckBridge.GetSecretState;
            Func<string, bool> sigIsOptionUnlocked = SpoilCheckBridge.IsOptionUnlocked;
            Func<string, bool, bool, bool> sigGetBool = SpoilCheckBridge.GetEffectiveBool;
            Func<string, int, int, int> sigGetInt = SpoilCheckBridge.GetEffectiveInt;
            Func<string, float, float, float> sigGetFloat = SpoilCheckBridge.GetEffectiveFloat;
            Func<string, string, string, string> sigGetString = SpoilCheckBridge.GetEffectiveString;
            Action<Action> sigSubscribe = SpoilCheckBridge.SubscribeEffectiveOptionsChanged;

            Action<Listing_Standard, string> sigDrawHeader = SpoilCheckBridge.DrawModSecretOptionsHeader;
            DrawBoolDelegate sigDrawBool = SpoilCheckBridge.DrawBoolSecretOption;
            DrawFloatDelegate sigDrawFloat = SpoilCheckBridge.DrawFloatSecretOption;
            DrawIntDelegate sigDrawInt = SpoilCheckBridge.DrawIntSecretOption;

            // 4. Registration & v1.1 call-site verification (Docs: API_Reference §3 & Advanced_And_Migration §4)
            var reg = new BridgeSecretRegistration
            {
                Id = "author.t9.conformance_secret",
                Category = BridgeSecretCategory.Discovery,
                OwnerModPackageId = "author.t9",
                OwnerModName = "T9 Conformance",
                RelatedModPackageIds = new[] { "author.t9" },
                RequiredModPackageIds = new[] { "author.t9" },
                TitleKey = "T9_Title",
                HintKey = "T9_Hint",
                RevealKey = "T9_Reveal",
                FallbackTitle = "Fallback Title",
                FallbackHint = "Fallback Hint",
                FallbackReveal = "Fallback Reveal",
                ObservationFlags = BridgeObservationFlags.UnfoggedZone | BridgeObservationFlags.DirectObservation,
                CombineMode = BridgeConditionCombineMode.AllOf,
                ObservationLevel = BridgeObservationLevel.Attentive,
                AttentiveDurationSeconds = 3.0f,
                AttentiveCumulative = false,
                ObservableAfterAction = false,
                AllowMissedOpportunityLetter = true,
                LinkedOptionIds = new[] { "author.t9.opt_float" }
            };
            bool secretRegistered = sigRegisterSecret(reg);
            bool attentiveConfigured = sigConfigureAttentive("author.t9.conformance_secret", true);
            sigRegisterDrawer("author.t9", (m, viewRect) => { _ = m; _ = viewRect; });

            var optBool = BridgeOptionRegistration.Bool("author.t9.opt_bool", "author.t9", "L", "T", false, reg.Id);
            var optInt = BridgeOptionRegistration.Int("author.t9.opt_int", "author.t9", "L", "T", 5, reg.Id);
            var optFloat = BridgeOptionRegistration.Float("author.t9.opt_float", "author.t9", "L", "T", 15f, reg.Id);
            var optString = new BridgeOptionRegistration
            {
                OptionId = "author.t9.opt_str",
                ModPackageId = "author.t9",
                LabelKey = "L",
                TooltipKey = "T",
                FallbackLabel = "String opt",
                FallbackTooltip = "Tip",
                ValueTypeCode = 3,
                SerializedDefault = "default",
                RequiredSecretIds = new[] { reg.Id }
            };
            bool optsRegistered =
                sigRegisterOption(optBool) &&
                sigRegisterOption(optInt) &&
                sigRegisterOption(optFloat) &&
                sigRegisterOption(optString);

            // 5. Opportunity lifecycle & named arguments (Docs: QuickStart §4, Advanced_And_Migration §2)
            var ctx = new BridgeOpportunityContext
            {
                Map = map,
                FocusCell = pawn != null ? pawn.Position : IntVec3.Invalid,
                Subjects = pawn != null ? new List<Thing> { pawn } : null,
                FramingRadiusCells = 4.5f,
                CustomPredicate = () => true,
                HideLocationInLetter = false
            };

            bool instantOk = sigNotifyInstant(reg.Id, ctx);
            long handle = sigOpenOpportunity(reg.Id, ctx);
            sigUpdateOpportunity(handle, ctx);
            sigCloseOpportunity(handle);
            sigCancelOpportunity(handle);

            // 6. Queries, effective values & ModSettings UI helpers (Docs: QuickStart §5, API_Reference §3)
            BridgeSecretState state = sigGetSecretState(reg.Id);
            bool unlocked = sigIsOptionUnlocked(optFloat.OptionId);
            bool bVal = sigGetBool(optBool.OptionId, false, false);
            int iVal = sigGetInt(optInt.OptionId, 5, 5);
            float fVal = sigGetFloat(optFloat.OptionId, 15f, 15f);
            string sVal = sigGetString(optString.OptionId, "default", "default");
            sigSubscribe(() => { });

            if (listing != null)
            {
                sigDrawHeader(listing, "author.t9");
                sigDrawBool(listing, optBool.OptionId, "Bool", ref bVal, "Tooltip");
                SpoilCheckBridge.DrawBoolSecretOption(listing, optBool.OptionId, "Bool default tip", ref bVal);
                sigDrawFloat(listing, optFloat.OptionId, "Float", ref fVal, 5f, 100f, "0", "%");
                SpoilCheckBridge.DrawFloatSecretOption(listing, optFloat.OptionId, "Float default fmt", ref fVal, 5f, 100f);
                sigDrawInt(listing, optInt.OptionId, "Int", ref iVal, 1, 10, "x");
                SpoilCheckBridge.DrawIntSecretOption(listing, optInt.OptionId, "Int default suffix", ref iVal, 1, 10);
            }

            _ = secretRegistered && attentiveConfigured && optsRegistered && instantOk && unlocked && bVal && iVal > 0 && fVal > 0f && sVal != null && state >= BridgeSecretState.Hidden;
        }
    }
}
