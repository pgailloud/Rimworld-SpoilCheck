// ============================================================================
// T9 — Public Documentation & Bridge API Conformance Compile Test (ABI v1.2)
//
// Compiles exclusively against PublicBridge/SpoilCheckBridge.cs (NO reference
// to SpoilCheck.dll) with TreatWarningsAsErrors=true.
// Verifies:
//   1. Every v1.0, v1.1, and v1.2 public signature documented in Docs/fr/ & Docs/en/
//   2. Zero CS0121 overload ambiguity for ALL v1.0/v1.1 positional, optional,
//      named, null, and delegate-group call sites of DrawFloatSecretOption and
//      DrawIntSecretOption when compiled against the v1.2 bridge.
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
        private delegate void DrawFloatV10Delegate(Listing_Standard listing, string optionId, string fallbackLabel, ref float fallbackSettingValue, float min, float max, string format, string suffix);
        private delegate void DrawFloatV12Delegate(Listing_Standard listing, string optionId, string fallbackLabel, ref float fallbackSettingValue, float min, float max, BridgeFloatOptionFormat options);
        private delegate void DrawIntV10Delegate(Listing_Standard listing, string optionId, string fallbackLabel, ref int fallbackSettingValue, int min, int max, string suffix);
        private delegate void DrawIntV12Delegate(Listing_Standard listing, string optionId, string fallbackLabel, ref int fallbackSettingValue, int min, int max, BridgeIntOptionFormat options);
        private delegate BridgeStatus ProbeAbiDelegate(Type abiType, out string diagnostic);

        public static void VerifyAllDocumentedSignaturesAndExamples(Map map, Pawn pawn, Listing_Standard listing)
        {
            // 1. Constants, diagnostics & status enum (Docs: API_Reference §1)
            string bridgeVer = SpoilCheckBridge.BridgeVersion;
            int expectedMajor = SpoilCheckBridge.ExpectedAbiMajorVersion;
            int minMinor = SpoilCheckBridge.MinAbiMinorVersion;
            int scanCount = SpoilCheckBridge.AssemblyScanCount;
            BridgeStatus status = SpoilCheckBridge.Status;
            bool active = SpoilCheckBridge.IsActive;
            SpoilCheckBridge.EnsureBound();

            ProbeAbiDelegate probeSig = SpoilCheckBridge.ProbeAbiTypeCompatibility;
            BridgeStatus probed = probeSig(typeof(object), out string diagnostic);
            Action<Action> sigBridgeReady = SpoilCheckBridge.SubscribeBridgeReady; // v1.2
            sigBridgeReady(() => { });
            _ = (bridgeVer?.Length ?? 0) + expectedMajor + minMinor + scanCount + (active ? 1 : 0) + (int)status + (int)probed + (diagnostic?.Length ?? 0);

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
            BridgeFloatDisplayMode[] allFloatModes =
            {
                BridgeFloatDisplayMode.Raw,
                BridgeFloatDisplayMode.PercentRatio,
                BridgeFloatDisplayMode.PercentDirect,
                BridgeFloatDisplayMode.Multiplier
            };
            _ = allCategories.Length + (int)allFlags + allCombines.Length + allLevels.Length + allStates.Length + allFloatModes.Length;

            // 3. Exact method-group signature locks (v1.0 + v1.1 + v1.2)
            Func<BridgeSecretRegistration, bool> sigRegisterSecret = SpoilCheckBridge.RegisterSecret;
            Func<BridgeOptionRegistration, bool> sigRegisterOption = SpoilCheckBridge.RegisterOption;
            Func<string, bool, bool> sigConfigureAttentive = SpoilCheckBridge.ConfigureSecretAttentiveMode;                        // v1.1
            Action<string, Action<Map, CellRect>> sigRegisterDrawer = SpoilCheckBridge.RegisterPhotoVisualDrawer;                  // v1.1 (void)
            Func<string, string[], bool> sigConfigureAnyReq = SpoilCheckBridge.ConfigureSecretAnyRequiredMods;                     // v1.2
            Func<string, BridgeObservationFlags, bool> sigConfigurePrereqs = SpoilCheckBridge.ConfigureSecretPrerequisites;        // v1.2
            Func<string, bool, float, float, float, BridgeFloatDisplayMode, bool> sigConfigureOptMeta = SpoilCheckBridge.ConfigureOptionMetadata; // v1.2

            Func<string, BridgeOpportunityContext, bool> sigNotifyInstant = SpoilCheckBridge.NotifyInstant;
            Func<string, BridgeOpportunityContext, long> sigOpenOpportunity = SpoilCheckBridge.OpenOpportunity;
            Action<long, BridgeOpportunityContext> sigUpdateOpportunity = SpoilCheckBridge.UpdateOpportunity;
            Action<long> sigCloseOpportunity = SpoilCheckBridge.CloseOpportunity;
            Action<long> sigCancelOpportunity = SpoilCheckBridge.CancelOpportunity;
            Func<string, int> sigActiveOppCount = SpoilCheckBridge.GetActiveOpportunityCount;                                      // v1.2
            Func<string, string[]> sigActiveOppIds = SpoilCheckBridge.GetActiveOpportunitySecretIds;                               // v1.2

            Func<string, BridgeSecretState> sigGetSecretState = SpoilCheckBridge.GetSecretState;
            Func<string, bool> sigIsOptionUnlocked = SpoilCheckBridge.IsOptionUnlocked;
            Func<string, bool, bool, bool> sigGetBool = SpoilCheckBridge.GetEffectiveBool;
            Func<string, int, int, int> sigGetInt = SpoilCheckBridge.GetEffectiveInt;
            Func<string, float, float, float> sigGetFloat = SpoilCheckBridge.GetEffectiveFloat;
            Func<string, string, string, string> sigGetString = SpoilCheckBridge.GetEffectiveString;
            Action<Action> sigSubscribe = SpoilCheckBridge.SubscribeEffectiveOptionsChanged;

            // v1.2 unlocked setters, resets & voluntary standalone migration
            Func<string, bool, bool> sigSetBool = SpoilCheckBridge.SetUnlockedBool;
            Func<string, int, bool> sigSetInt = SpoilCheckBridge.SetUnlockedInt;
            Func<string, float, bool> sigSetFloat = SpoilCheckBridge.SetUnlockedFloat;
            Func<string, string, bool> sigSetString = SpoilCheckBridge.SetUnlockedString;
            Func<string, bool> sigResetOpt = SpoilCheckBridge.ResetUnlockedOption;
            Func<string, int> sigResetMod = SpoilCheckBridge.ResetUnlockedOptionsForMod;
            Action<string, string> sigReportStandalone = SpoilCheckBridge.ReportStandaloneOptionValue;
            Func<string, string, bool> sigImportSingle = SpoilCheckBridge.TryImportStandaloneOption;
            Func<string, int> sigImportGroup = SpoilCheckBridge.ImportUnlockedStandaloneOptionsForMod;

            // UI helpers: lock BOTH v1.0 AND v1.2 overload signatures via exact delegates (proves zero CS0121!)
            Action<Listing_Standard, string> sigDrawHeader = SpoilCheckBridge.DrawModSecretOptionsHeader;
            DrawBoolDelegate sigDrawBool = SpoilCheckBridge.DrawBoolSecretOption;
            DrawFloatV10Delegate sigDrawFloatV10 = SpoilCheckBridge.DrawFloatSecretOption;
            DrawFloatV12Delegate sigDrawFloatV12 = SpoilCheckBridge.DrawFloatSecretOption;
            DrawIntV10Delegate sigDrawIntV10 = SpoilCheckBridge.DrawIntSecretOption;
            DrawIntV12Delegate sigDrawIntV12 = SpoilCheckBridge.DrawIntSecretOption;

            // 4. Registration & v1.1/v1.2 call-site verification
            var reg = new BridgeSecretRegistration
            {
                Id = "author.t9.conformance_secret",
                Category = BridgeSecretCategory.Discovery,
                OwnerModPackageId = "author.t9",
                OwnerModName = "T9 Conformance",
                RelatedModPackageIds = new[] { "author.t9" },
                RequiredModPackageIds = new[] { "author.t9" },
                AnyRequiredModPackageIds = new[] { "author.variant_a", "author.variant_b" },
                TitleKey = "T9_Title",
                HintKey = "T9_Hint",
                RevealKey = "T9_Reveal",
                FallbackTitle = "Fallback Title",
                FallbackHint = "Fallback Hint",
                FallbackReveal = "Fallback Reveal",
                PrerequisiteFlags = BridgeObservationFlags.UnfoggedZone | BridgeObservationFlags.CustomPredicate,
                ObservationFlags = BridgeObservationFlags.ColonistInvolved | BridgeObservationFlags.DirectObservation,
                CombineMode = BridgeConditionCombineMode.AnyOf,
                ObservationLevel = BridgeObservationLevel.Attentive,
                AttentiveDurationSeconds = 3.0f,
                AttentiveCumulative = false,
                ObservableAfterAction = false,
                AllowMissedOpportunityLetter = true,
                LinkedOptionIds = new[] { "author.t9.opt_float" }
            };
            bool secretRegistered = sigRegisterSecret(reg);
            bool attentiveConfigured = sigConfigureAttentive(reg.Id, true);
            bool anyReqConfigured = sigConfigureAnyReq(reg.Id, new[] { "author.variant_a" });
            bool prereqsConfigured = sigConfigurePrereqs(reg.Id, BridgeObservationFlags.UnfoggedZone | BridgeObservationFlags.CustomPredicate);
            sigRegisterDrawer("author.t9", (m, viewRect) => { _ = m; _ = viewRect; });

            var optBool = BridgeOptionRegistration.Bool("author.t9.opt_bool", "author.t9", "L", "T", false, reg.Id);
            var optInt = BridgeOptionRegistration.Int("author.t9.opt_int", "author.t9", "L", "T", 5, reg.Id);
            optInt.HasRange = true;
            optInt.MinValue = 1f;
            optInt.MaxValue = 20f;
            optInt.Step = 2f;
            var optFloat = BridgeOptionRegistration.Float("author.t9.opt_float", "author.t9", "L", "T", 0.15f, reg.Id);
            optFloat.HasRange = true;
            optFloat.MinValue = 0.05f;
            optFloat.MaxValue = 1.0f;
            optFloat.Step = 0.05f;
            optFloat.DisplayMode = BridgeFloatDisplayMode.PercentRatio;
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
                sigRegisterOption(optString) &&
                sigConfigureOptMeta(optFloat.OptionId, true, 0.05f, 1.0f, 0.05f, BridgeFloatDisplayMode.PercentRatio);

            // 5. Opportunity lifecycle & v1.2 diagnostics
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
            int activeAll = SpoilCheckBridge.GetActiveOpportunityCount();
            int activeMod = sigActiveOppCount("author.t9");
            string[] activeIdsDefault = SpoilCheckBridge.GetActiveOpportunitySecretIds();
            string[] activeIdsMod = sigActiveOppIds("author.t9");
            sigCloseOpportunity(handle);
            sigCancelOpportunity(handle);

            // 6. Queries, effective values, v1.2 setters/resets & standalone migration
            BridgeSecretState state = sigGetSecretState(reg.Id);
            bool unlocked = sigIsOptionUnlocked(optFloat.OptionId);
            bool bVal = sigGetBool(optBool.OptionId, false, false);
            int iVal = sigGetInt(optInt.OptionId, 5, 5);
            float fVal = sigGetFloat(optFloat.OptionId, 0.15f, 0.15f);
            string sVal = sigGetString(optString.OptionId, "default", "default");
            sigSubscribe(() => { });

            bool setOk =
                sigSetBool(optBool.OptionId, true) &&
                sigSetInt(optInt.OptionId, 9) &&
                sigSetFloat(optFloat.OptionId, 0.25f) &&
                sigSetString(optString.OptionId, "custom");
            bool resetOneOk = sigResetOpt(optFloat.OptionId);
            int resetModCount = sigResetMod("author.t9");
            sigReportStandalone(optFloat.OptionId, "0.5");
            bool importOneOk = sigImportSingle(optFloat.OptionId, "0.5") || SpoilCheckBridge.TryImportStandaloneOption(optFloat.OptionId);
            int importGroupCount = sigImportGroup("author.t9");

            // 7. Exhaustive v1.0 / v1.1 / v1.2 UI helper call-site compatibility (ZERO CS0121!)
            if (listing != null)
            {
                sigDrawHeader(listing, "author.t9");
                sigDrawBool(listing, optBool.OptionId, "Bool", ref bVal, "Tooltip");
                SpoilCheckBridge.DrawBoolSecretOption(listing, optBool.OptionId, "Bool default tip", ref bVal);

                // Legacy v1.0 / v1.1 DrawFloatSecretOption calls (positional, optional, named, null!)
                sigDrawFloatV10(listing, optFloat.OptionId, "Float v1.0 delegate", ref fVal, 0.05f, 1.0f, "0.#", "%");
                SpoilCheckBridge.DrawFloatSecretOption(listing, optFloat.OptionId, "Float 6-arg", ref fVal, 0.05f, 1.0f);
                SpoilCheckBridge.DrawFloatSecretOption(listing, optFloat.OptionId, "Float 7-arg format", ref fVal, 0.05f, 1.0f, "0.00");
                SpoilCheckBridge.DrawFloatSecretOption(listing, optFloat.OptionId, "Float 7-arg null", ref fVal, 0.05f, 1.0f, null);
                SpoilCheckBridge.DrawFloatSecretOption(listing, optFloat.OptionId, "Float 8-arg", ref fVal, 0.05f, 1.0f, "0.#", "%");
                SpoilCheckBridge.DrawFloatSecretOption(listing, optFloat.OptionId, "Float named format", ref fVal, 0.05f, 1.0f, format: "0.##");
                SpoilCheckBridge.DrawFloatSecretOption(listing, optFloat.OptionId, "Float named suffix", ref fVal, 0.05f, 1.0f, suffix: "x");
                SpoilCheckBridge.DrawFloatSecretOption(listing, optFloat.OptionId, "Float named both", ref fVal, 0.05f, 1.0f, format: "0", suffix: "%");

                // New v1.2 DrawFloatSecretOption struct overload
                var floatFmt = new BridgeFloatOptionFormat
                {
                    Step = 0.05f,
                    DisplayMode = BridgeFloatDisplayMode.PercentRatio,
                    Format = "0",
                    Suffix = "",
                    FallbackTooltip = "Standalone float tooltip"
                };
                sigDrawFloatV12(listing, optFloat.OptionId, "Float v1.2 delegate", ref fVal, 0.05f, 1.0f, floatFmt);
                SpoilCheckBridge.DrawFloatSecretOption(listing, optFloat.OptionId, "Float v1.2 call", ref fVal, 0.05f, 1.0f, floatFmt);

                // Legacy v1.0 / v1.1 DrawIntSecretOption calls (positional, optional, named, null!)
                sigDrawIntV10(listing, optInt.OptionId, "Int v1.0 delegate", ref iVal, 1, 20, "x");
                SpoilCheckBridge.DrawIntSecretOption(listing, optInt.OptionId, "Int 6-arg", ref iVal, 1, 20);
                SpoilCheckBridge.DrawIntSecretOption(listing, optInt.OptionId, "Int 7-arg", ref iVal, 1, 20, "x");
                SpoilCheckBridge.DrawIntSecretOption(listing, optInt.OptionId, "Int 7-arg null", ref iVal, 1, 20, null);
                SpoilCheckBridge.DrawIntSecretOption(listing, optInt.OptionId, "Int named suffix", ref iVal, 1, 20, suffix: "%");

                // New v1.2 DrawIntSecretOption struct overload
                var intFmt = new BridgeIntOptionFormat
                {
                    Step = 2,
                    Suffix = "x",
                    FallbackTooltip = "Standalone int tooltip"
                };
                sigDrawIntV12(listing, optInt.OptionId, "Int v1.2 delegate", ref iVal, 1, 20, intFmt);
                SpoilCheckBridge.DrawIntSecretOption(listing, optInt.OptionId, "Int v1.2 call", ref iVal, 1, 20, intFmt);
            }

            _ = secretRegistered && attentiveConfigured && anyReqConfigured && prereqsConfigured && optsRegistered &&
                instantOk && unlocked && bVal && iVal > 0 && fVal > 0f && sVal != null && state >= BridgeSecretState.Hidden &&
                setOk && resetOneOk && importOneOk &&
                (activeAll + activeMod + activeIdsDefault.Length + activeIdsMod.Length + resetModCount + importGroupCount) >= 0;
        }
    }
}
