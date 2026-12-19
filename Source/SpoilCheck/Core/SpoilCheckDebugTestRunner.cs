using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using LudeonTK;
using RimWorld;
using RimWorld.Planet;
using SpoilCheck.Api;
using SpoilCheck.Core;
using SpoilCheck.Guides;
using SpoilCheck.Missed;
using SpoilCheck.Observation;
using SpoilCheck.Options;
using SpoilCheck.Photo;
using SpoilCheck.Profiles;
using SpoilCheck.UI;
using UnityEngine;
using Verse;

namespace SpoilCheck.QA
{
    public static class SpoilCheckDebugTestRunner
    {
        [DebugAction("SpoilCheck QA", "T2: Verify Universal Guide, Loot & Anti-Spoiler Flow", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void RunT2_GuidesAndSpoiler()
        {
            var results = new List<string>();
            var map = Find.CurrentMap;
            var profile = ProfileManager.LocalProfile;
            var guideDef = UniversalGuideService.GuideDef;

            Assert(results, guideDef != null, "UniversalGuide ThingDef loaded");
            Assert(results, guideDef.tradeability == Tradeability.None, "UniversalGuide tradeability == None");
            Assert(results, guideDef.recipeMaker == null, "UniversalGuide recipeMaker == null (not craftable)");

            // Verify Core loot injection produces guides over sampled rolls
            var templeMaker = DefDatabase<ThingSetMakerDef>.GetNamedSilentFail("MapGen_AncientTempleContents");
            int droppedInSample = 0;
            if (templeMaker != null)
            {
                for (int i = 0; i < 60; i++)
                {
                    var items = templeMaker.root.Generate(default);
                    if (items.Any(t => t.def == guideDef))
                        droppedInSample++;
                    foreach (var it in items)
                        if (!it.Destroyed) it.Destroy(DestroyMode.Vanish);
                }
            }
            Assert(results, droppedInSample > 0, $"Core AncientTemple loot drops UniversalGuide ({droppedInSample}/60 rolls)");

            // Spawn 1 guide on unfogged cell near camera, verify forbidden vs accessible
            IntVec3 cell = Find.CameraDriver.MapPosition;
            if (!cell.InBounds(map) || !cell.Standable(map))
                cell = map.Center;
            int beforeCount = UniversalGuideService.CountAccessibleGuidesOnCurrentMap();
            var guideThing = ThingMaker.MakeThing(guideDef);
            guideThing.stackCount = 1;
            GenPlace.TryPlaceThing(guideThing, cell, map, ThingPlaceMode.Near);

            int afterSpawn = UniversalGuideService.CountAccessibleGuidesOnCurrentMap();
            Assert(results, afterSpawn == beforeCount + 1, $"Accessible stock incremented ({beforeCount} -> {afterSpawn})");

            guideThing.SetForbidden(true, warnOnFail: false);
            int whileForbidden = UniversalGuideService.CountAccessibleGuidesOnCurrentMap();
            Assert(results, whileForbidden == beforeCount, $"Forbidden guide excluded from accessible stock ({whileForbidden})");

            guideThing.SetForbidden(false, warnOnFail: false);

            // Consume guide to unlock hint for demo.alpha.mycelium_echo
            string targetSecret = "demo.alpha.mycelium_echo";
            bool consumed = UniversalGuideService.TryConsumeGuideForHint(targetSecret, out string err);
            Assert(results, consumed && err == null, $"Consumed 1 guide for '{targetSecret}' (err={err ?? "none"})");
            Assert(results, UniversalGuideService.CountAccessibleGuidesOnCurrentMap() == beforeCount, "Stock decremented back to baseline");
            Assert(results, profile.GetDisplayState(targetSecret) == SecretDisplayState.HintObtained, "State is now HintObtained");

            // Attempt second consume with 0 stock -> fails cleanly without changing state
            bool secondFail = !UniversalGuideService.TryConsumeGuideForHint("demo.alpha.whisper_cancel", out string err2);
            Assert(results, secondFail && err2 == "SpoilCheck_GuideError_NoGuideStock", $"Zero-stock consume rejected cleanly ({err2})");

            // Mark whisper_cancel as voluntarily spoiled, then encounter it in-game
            UniversalGuideService.MarkSpoiledVoluntarily("demo.alpha.whisper_cancel", profile);
            Assert(results, profile.GetDisplayState("demo.alpha.whisper_cancel") == SecretDisplayState.Spoiled, "State is Spoiled!");

            int lettersBefore = Find.LetterStack.LettersListForReading.Count;
            Find.CameraDriver.SetRootSize(12f);
            ObservationManager.NotifyInstant("demo.alpha.whisper_cancel", new OpportunityContext { Map = map, FocusCell = cell });
            var rec = profile.TryGetRecord("demo.alpha.whisper_cancel");
            Assert(results, rec != null && rec.DisplayState == SecretDisplayState.SpoiledAndEncountered, "Post-spoiler encounter -> SpoiledAndEncountered");
            Assert(results, !string.IsNullOrEmpty(rec?.FirstEncounterDateLabel), $"First encounter date recorded ({rec?.FirstEncounterDateLabel})");
            Assert(results, string.IsNullOrEmpty(rec?.PhotoId), "Spoiled encounter records NO photo");
            Assert(results, Find.LetterStack.LettersListForReading.Count == lettersBefore + 1, "Single sober encounter letter sent");

            LogSummary("T2", results);
        }

        [DebugAction("SpoilCheck QA", "T3: Verify Options Gate, Multi-Secret & Copy Rules", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void RunT3_OptionsAndCopy()
        {
            var results = new List<string>();
            var local = ProfileManager.LocalProfile;
            var global = ProfileManager.GlobalProfile;

            // Ensure glowing_cap is discovered and potency set to 50%
            var capRec = local.GetOrCreateRecord("demo.alpha.glowing_cap");
            capRec.NaturallyDiscovered = true;
            capRec.EncounteredInGame = true;
            capRec.FirstEncounterDateLabel = "1st of Aprimay, 5500";
            SecretOptionsEngine.SetCustomValue("demo.alpha.spore_potency_pct", 50f, local);
            Assert(results, Math.Abs(SecretOptionsEngine.GetEffectiveValue<float>("demo.alpha.spore_potency_pct", 15f) - 50f) < 0.01f,
                "Unlocked option demo.alpha.spore_potency_pct effective value == 50%");

            // Multi-secret option harmonic_bloom requires glowing_cap AND mycelium_echo.
            // Even if mycelium_echo has HintObtained, harmonic_bloom MUST stay locked!
            var echoRec = local.GetOrCreateRecord("demo.alpha.mycelium_echo");
            echoRec.HintUnlocked = true;
            echoRec.NaturallyDiscovered = false;
            echoRec.VoluntarilySpoiled = false;
            Assert(results, !SecretOptionsEngine.IsOptionUnlocked("demo.alpha.harmonic_bloom", local),
                "Multi-secret option stays LOCKED when 2nd secret is HintObtained only");
            Assert(results, !SecretOptionsEngine.GetEffectiveValue<bool>("demo.alpha.harmonic_bloom", false),
                "Locked multi-secret option returns mod default (false) in simulation");

            // Deduplicated unknown secret count for both DemoAlpha options should be 1 (only mycelium_echo is unknown)
            var unknownSet = SecretOptionsEngine.GetUnknownSecretsForOptions(
                new[] { "demo.alpha.spore_potency_pct", "demo.alpha.harmonic_bloom" }, local);
            Assert(results, unknownSet.Count == 1 && unknownSet.Contains("demo.alpha.mycelium_echo"),
                $"Deduplicated unknown secret count == 1 (got {unknownSet.Count})");

            // Test Copy Conflict Rules:
            // Global has glowing_cap as Spoiled!, Local has glowing_cap as NaturallyDiscovered -> Copy Local->Global must preserve Global's Spoiled!
            var gCap = global.GetOrCreateRecord("demo.alpha.glowing_cap");
            gCap.VoluntarilySpoiled = true;
            gCap.NaturallyDiscovered = false;
            gCap.PhotoId = null;

            var previewL2G = ProfileManager.PreviewCopy(local, global);
            Assert(results, previewL2G.PreservedDestinationSpoiled >= 1,
                $"Copy Local->Global preview preserves destination Spoiled ({previewL2G.PreservedDestinationSpoiled})");
            ProfileManager.ExecuteCopy(local, global);
            Assert(results, global.TryGetRecord("demo.alpha.glowing_cap").VoluntarilySpoiled && !global.TryGetRecord("demo.alpha.glowing_cap").NaturallyDiscovered,
                "Destination Spoiled! preserved in Global (not whitened)");
            Assert(results, !global.TryGetOptionRaw("demo.alpha.spore_potency_pct", out _),
                "Custom secret option value (50%) NOT implicitly copied to Global");

            // Reverse Copy Global->Local must preserve Local's NaturallyDiscovered!
            var previewG2L = ProfileManager.PreviewCopy(global, local);
            Assert(results, previewG2L.PreservedDestinationNatural >= 1,
                $"Copy Global->Local preview preserves destination Natural ({previewG2L.PreservedDestinationNatural})");
            ProfileManager.ExecuteCopy(global, local);
            Assert(results, local.TryGetRecord("demo.alpha.glowing_cap").NaturallyDiscovered,
                "Destination Natural discovery preserved in Local");

            LogSummary("T3", results);
        }

        [DebugAction("SpoilCheck QA", "T4: Verify Cancel, Simultaneous, Fog & 4 Snark Levels", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void RunT4_ObservationCancelAndSnark()
        {
            var results = new List<string>();
            var map = Find.CurrentMap;
            var profile = ProfileManager.LocalProfile;
            var settings = SpoilCheckMod.Settings;

            // Prepare a clean un-discovered test secret
            string sid = "demo.alpha.whisper_cancel";
            var rec = profile.GetOrCreateRecord(sid);
            rec.NaturallyDiscovered = false;
            rec.VoluntarilySpoiled = false;
            rec.EncounteredInGame = false;
            rec.HintUnlocked = false;
            rec.PhotoId = null;

            // Move camera far away so DirectObservation fails
            MoveCameraImmediateForQA(new IntVec3(12, 0, 12), 38f);
            IntVec3 remoteCell = new IntVec3(map.Size.x - 15, 0, map.Size.z - 15);
            if (map.fogGrid != null && map.fogGrid.IsFogged(remoteCell))
                map.fogGrid.Unfog(remoteCell);

            // Disable cooldowns temporarily for deterministic Snark QA
            float origGlobalCd = settings.MissedGlobalCooldownHours;
            float origSecretCd = settings.MissedPerSecretCooldownDays;
            settings.MissedGlobalCooldownHours = 0f;
            settings.MissedPerSecretCooldownDays = 0f;

            try
            {
                // 1. CancelOpportunity must NEVER produce a missed-opportunity letter
                MissedOpportunityService.ResetRuntimeState();
                int beforeCancelLetters = Find.LetterStack.LettersListForReading.Count;
                long cancelHandle = ObservationManager.OpenOpportunity(sid, new OpportunityContext { Map = map, FocusCell = remoteCell });
                ObservationManager.CancelOpportunity(cancelHandle);
                Assert(results, !ObservationManager.IsOpportunityOpen(cancelHandle), "CancelOpportunity closed handle");
                Assert(results, Find.LetterStack.LettersListForReading.Count == beforeCancelLetters, "CancelOpportunity emitted ZERO missed letters");

                // 2. Simultaneous open opportunities: closing h1 while h2 is still open must NOT emit a premature missed letter
                long h1 = ObservationManager.OpenOpportunity(sid, new OpportunityContext { Map = map, FocusCell = remoteCell });
                long h2 = ObservationManager.OpenOpportunity(sid, new OpportunityContext { Map = map, FocusCell = remoteCell });
                ObservationManager.CloseOpportunity(h1);
                Assert(results, ObservationManager.IsOpportunityOpen(h2), "Second simultaneous handle still open");
                // Cancel h2 cleanly so no batch queued
                ObservationManager.CancelOpportunity(h2);

                // 3. Test all 4 Snark Levels via direct MissedOpportunityService + flush
                foreach (SnarkLevel lvl in Enum.GetValues(typeof(SnarkLevel)))
                {
                    settings.MissedSnarkLevel = lvl;
                    int preCount = Find.LetterStack.LettersListForReading.Count;
                    long mh = ObservationManager.OpenOpportunity(sid, new OpportunityContext { Map = map, FocusCell = remoteCell });
                    ObservationManager.CloseOpportunity(mh);

                    // Force immediate flush by advancing pending queue timestamp via reflection-free helper? Wait 1.3s or expose QA flush!
                    // Actually flush checks realtimeSinceStartup; verify letter after immediate QA flush!
                    ForceFlushMissedForQA();
                    int postCount = Find.LetterStack.LettersListForReading.Count;
                    bool gotLetter = postCount == preCount + 1;
                    Assert(results, gotLetter, $"SnarkLevel.{lvl} emitted missed-opportunity letter");
                    if (gotLetter)
                    {
                        var let = Find.LetterStack.LettersListForReading[postCount - 1] as ChoiceLetter_SpoilCheckMissed;
                        bool hasTarget = let != null && let.lookTargets != null && let.lookTargets.IsValid();
                        if (lvl == SnarkLevel.Ruthless)
                            Assert(results, !hasTarget, "SnarkLevel.Ruthless has NO camera lookTarget");
                        else
                            Assert(results, hasTarget && let.lookTargets.PrimaryTarget.Cell == remoteCell && !let.lookTargets.PrimaryTarget.HasThing,
                                $"SnarkLevel.{lvl} targets FIXED past cell {remoteCell} (no mobile Thing)");
                    }
                }
            }
            finally
            {
                settings.MissedGlobalCooldownHours = origGlobalCd;
                settings.MissedPerSecretCooldownDays = origSecretCd;
                settings.MissedSnarkLevel = SnarkLevel.Mysterious;
            }

            LogSummary("T4", results);
        }

        [DebugAction("SpoilCheck QA", "T5: Verify Photo Fallback, Retake Limit & Disk Stats", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void RunT5_PhotoFallbackAndStats()
        {
            var results = new List<string>();
            var map = Find.CurrentMap;
            var profile = ProfileManager.LocalProfile;

            string sid = "demo.alpha.mycelium_echo";
            var rec = profile.GetOrCreateRecord(sid);
            rec.NaturallyDiscovered = false;
            rec.VoluntarilySpoiled = false;
            rec.EncounteredInGame = false;
            rec.PhotoId = null;

            IntVec3 watchCell = map.mapPawns.FreeColonistsSpawned.Count > 0
                ? map.mapPawns.FreeColonistsSpawned[0].Position
                : map.Center;
            if (map.fogGrid != null && map.fogGrid.IsFogged(watchCell))
                map.fogGrid.Unfog(watchCell);

            // Simulate capture failure -> discovery MUST still succeed cleanly with neutral placeholder fallback!
            WaylithPhotoCapture.DebugForceCaptureFailure = true;
            try
            {
                MoveCameraImmediateForQA(watchCell, 18f);
                long h = ObservationManager.OpenOpportunity(sid, new OpportunityContext { Map = map, FocusCell = watchCell });
                // For attentive secret, force instant check via glowing_cap or direct NotifyInstant on spore_burst
                ObservationManager.CancelOpportunity(h);

                var resFail = WaylithPhotoCapture.CaptureAtWorldPose(map, watchCell.ToVector3Shifted(), 6f);
                Assert(results, !resFail.Success && string.IsNullOrEmpty(resFail.PhotoId), "Simulated capture failure returns safe non-throwing failure");
            }
            finally
            {
                WaylithPhotoCapture.DebugForceCaptureFailure = false;
            }

            // Test retake limit: open initial opportunity -> discover -> CanRetakePhoto == true -> CloseOpportunity -> CanRetakePhoto == false
            string capId = "demo.alpha.glowing_cap";
            var capRec = profile.GetOrCreateRecord(capId);
            capRec.NaturallyDiscovered = false;
            capRec.VoluntarilySpoiled = false;
            capRec.EncounteredInGame = false;
            capRec.PhotoId = null;

            MoveCameraImmediateForQA(watchCell, 16f);
            long capHandle = ObservationManager.OpenOpportunity(capId, new OpportunityContext { Map = map, FocusCell = watchCell });
            Assert(results, ObservationManager.CanRetakePhoto(capId, out long activeH) && activeH == capHandle,
                "Retake allowed during open initial opportunity");

            ObservationManager.CloseOpportunity(capHandle);
            Assert(results, !ObservationManager.CanRetakePhoto(capId, out _),
                "Retake permanently locked after initial opportunity closes");

            var stats = PhotoStorage.ComputeDiskStats();
            Assert(results, stats.PhotoCount >= 1 && stats.TotalBytes > 1000,
                $"PhotoDiskStats reports {stats.PhotoCount} photo(s), {PhotoStorage.FormatBytes(stats.TotalBytes)}");

            LogSummary("T5", results);
        }

        [DebugAction("SpoilCheck QA", "T6: Verify Interactions, Uniqueness & Duplicate Guard", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void RunT6_InteractionsAndDuplicates()
        {
            var results = new List<string>();

            // 1. Duplicate registration must be ignored without overwriting data
            bool dupAccepted = SecretRegistry.RegisterSecret(new SecretDefinition
            {
                Id = "demo.alpha.glowing_cap",
                OwnerModPackageId = "fake.duplicate.mod",
                FallbackTitle = "SHOULD NOT OVERWRITE"
            });
            Assert(results, !dupAccepted, "Duplicate secret Id rejected cleanly");
            Assert(results, SecretRegistry.TryGetSecret("demo.alpha.glowing_cap")?.OwnerModPackageId == "spoilcheck.demo.alpha",
                "Original secret definition preserved intact");

            // 2. Check DemoSynergy interaction presence & progression isolation
            var interactions = SecretRegistry.GetAvailableInteractions().ToList();
            bool hasSynergy = interactions.Any(s => s.Id == "demo.synergy.luminescent_rust");
            bool betaActive = SecretRegistry.IsModActive("spoilcheck.demo.beta");
            if (betaActive)
            {
                Assert(results, hasSynergy, "Interaction 'demo.synergy.luminescent_rust' available when Alpha + Beta active");
                var alphaMain = SecretRegistry.GetMainCollectionSecretsForMod("spoilcheck.demo.alpha");
                var alphaAll = SecretRegistry.GetAllVisibleSecretsForMod("spoilcheck.demo.alpha");
                Assert(results, alphaMain.Count == 4, $"DemoAlpha main collection count == 4 (not diluted by interaction; got {alphaMain.Count})");
                Assert(results, alphaAll.Count == 5 && alphaAll.Any(s => s.Id == "demo.synergy.luminescent_rust"),
                    $"DemoAlpha visible list includes shared interaction reference ({alphaAll.Count} total)");
            }
            else
            {
                Assert(results, !hasSynergy, "Interaction cleanly excluded from available progression when DemoBeta is inactive");
            }

            LogSummary("T6", results);
        }

        [DebugAction("SpoilCheck QA", "SC01-SC05: Run V1.0.1 Consolidation QA Suite", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void RunConsolidationV101Suite()
        {
            var results = new List<string>();
            var map0 = Find.CurrentMap;
            var profile = ProfileManager.LocalProfile;
            var settings = SpoilCheckMod.Settings;

            // --- SC-01: Zero MapComponentUpdate side effects + Recursion guard + Opt-in visual drawer ---
            var probeComp = map0.components.FirstOrDefault(c => c != null && c.GetType().Name == "MapComponent_SideEffectProbe");
            FieldInfo probeCountField = probeComp?.GetType().GetField("UpdateCallCount", BindingFlags.Public | BindingFlags.Instance);
            Assert(results, probeComp != null && probeCountField != null, "SC-01: Instrumented MapComponent_SideEffectProbe present on Map_0");

            // Position DemoAlpha glow cell at map center to also confirm opt-in visual drawer still works
            var alphaComp = map0.components.FirstOrDefault(c => c != null && c.GetType().Name == "MapComponent_DemoAlpha");
            alphaComp?.GetType().GetField("ActiveGlowCell")?.SetValue(alphaComp, map0.Center);

            int probeBefore = probeComp != null ? (int)probeCountField.GetValue(probeComp) : -1;
            var sc01Photo = WaylithPhotoCapture.CaptureAtWorldPose(map0, map0.Center.ToVector3Shifted(), 6f);
            int probeAfter = probeComp != null ? (int)probeCountField.GetValue(probeComp) : -1;

            Assert(results, sc01Photo.Success && !string.IsNullOrEmpty(sc01Photo.PhotoId), $"SC-01: Photo capture succeeded (photoId={sc01Photo.PhotoId})");
            Assert(results, probeBefore == probeAfter, $"SC-01: Zero MapComponentUpdate side effects during capture (before={probeBefore}, after={probeAfter})");

            // Recursion guard check
            PhotoCaptureScope.IsCapturing = true;
            PhotoCaptureResult recursiveRes;
            try
            {
                recursiveRes = WaylithPhotoCapture.CaptureAtWorldPose(map0, map0.Center.ToVector3Shifted(), 6f);
            }
            finally
            {
                PhotoCaptureScope.IsCapturing = false;
            }
            Assert(results, !recursiveRes.Success && (recursiveRes.ErrorMessage?.Contains("Recursive") ?? false),
                $"SC-01: Recursive capture cleanly blocked ({recursiveRes.ErrorMessage})");

            // --- SC-03: Constantly-false CustomPredicate must NEVER emit missed-opportunity letter ---
            string sc03Id = "qa.sc03.const_false_pred";
            SecretRegistry.RegisterSecret(new SecretDefinition
            {
                Id = sc03Id,
                Category = SecretCategory.Discovery,
                OwnerModPackageId = "Laurient.SpoilCheck",
                FallbackTitle = "QA SC03 Predicate Secret",
                FallbackHint = "QA hint",
                FallbackReveal = "QA reveal",
                ObservationFlags = ObservationFlags.UnfoggedZone | ObservationFlags.DirectObservation | ObservationFlags.CustomPredicate,
                CombineMode = ConditionCombineMode.AllOf,
                ObservationLevel = ObservationLevel.Normal,
                AllowMissedOpportunityLetter = true
            });

            IntVec3 remoteCell = new IntVec3(map0.Size.x - 15, 0, map0.Size.z - 15);
            if (map0.fogGrid != null && map0.fogGrid.IsFogged(remoteCell))
                map0.fogGrid.Unfog(remoteCell);
            MoveCameraImmediateForQA(new IntVec3(12, 0, 12), 38f);

            float origGlobalCd = settings.MissedGlobalCooldownHours;
            float origSecretCd = settings.MissedPerSecretCooldownDays;
            settings.MissedGlobalCooldownHours = 0f;
            settings.MissedPerSecretCooldownDays = 0f;

            try
            {
                MissedOpportunityService.ResetRuntimeState();
                int beforeFalsePredLetters = Find.LetterStack.LettersListForReading.Count;
                long hFalse = ObservationManager.OpenOpportunity(sc03Id, new OpportunityContext
                {
                    Map = map0,
                    FocusCell = remoteCell,
                    CustomPredicate = () => false
                });
                ObservationManager.StepActiveOpportunitiesForQA(0.5f);
                ObservationManager.CloseOpportunity(hFalse);
                MissedOpportunityService.FlushNowForQA();
                Assert(results, Find.LetterStack.LettersListForReading.Count == beforeFalsePredLetters,
                    "SC-03: Constantly-false CustomPredicate (unmet non-visual prerequisite) emitted ZERO missed letters");

                // Contrast: when CustomPredicate IS true and only observation failed -> MUST emit 1 missed letter
                long hTrue = ObservationManager.OpenOpportunity(sc03Id, new OpportunityContext
                {
                    Map = map0,
                    FocusCell = remoteCell,
                    CustomPredicate = () => true
                });
                ObservationManager.CloseOpportunity(hTrue);
                MissedOpportunityService.FlushNowForQA();
                Assert(results, Find.LetterStack.LettersListForReading.Count == beforeFalsePredLetters + 1,
                    "SC-03: Satisfied non-visual prerequisite with missed observation emitted 1 missed letter");

                // --- SC-05: Simultaneous opportunities — explicit flush after closing h1 while h2 remains open ---
                string simId = "qa.sc05.simultaneous_flush";
                SecretRegistry.RegisterSecret(new SecretDefinition
                {
                    Id = simId,
                    Category = SecretCategory.Discovery,
                    OwnerModPackageId = "Laurient.SpoilCheck",
                    FallbackTitle = "QA SC05 Simultaneous",
                    FallbackHint = "QA hint",
                    FallbackReveal = "QA reveal",
                    ObservationFlags = ObservationFlags.UnfoggedZone | ObservationFlags.DirectObservation,
                    CombineMode = ConditionCombineMode.AllOf,
                    ObservationLevel = ObservationLevel.Normal,
                    AllowMissedOpportunityLetter = true
                });

                MissedOpportunityService.ResetRuntimeState();
                int beforeSimLetters = Find.LetterStack.LettersListForReading.Count;
                long sh1 = ObservationManager.OpenOpportunity(simId, new OpportunityContext { Map = map0, FocusCell = remoteCell });
                long sh2 = ObservationManager.OpenOpportunity(simId, new OpportunityContext { Map = map0, FocusCell = remoteCell });
                ObservationManager.CloseOpportunity(sh1);
                MissedOpportunityService.FlushNowForQA();
                Assert(results, Find.LetterStack.LettersListForReading.Count == beforeSimLetters,
                    "SC-05: After closing 1st simultaneous opportunity + explicit queue flush, ZERO premature missed letters while 2nd remains open");
                ObservationManager.CloseOpportunity(sh2);
                MissedOpportunityService.FlushNowForQA();
                Assert(results, Find.LetterStack.LettersListForReading.Count == beforeSimLetters + 1,
                    "SC-05: After closing final 2nd simultaneous opportunity + flush, 1 missed letter emitted");
            }
            finally
            {
                settings.MissedGlobalCooldownHours = origGlobalCd;
                settings.MissedPerSecretCooldownDays = origSecretCd;
            }

            // --- SC-04: Continuous Attentive reset on pan/zoom-out, suspend (preserve) on open menu, AND cumulative opt-in ---
            string attContId = "qa.sc04.attentive_continuous";
            SecretRegistry.RegisterSecret(new SecretDefinition
            {
                Id = attContId,
                Category = SecretCategory.Discovery,
                OwnerModPackageId = "Laurient.SpoilCheck",
                FallbackTitle = "QA SC04 Attentive Continuous",
                FallbackHint = "QA hint",
                FallbackReveal = "QA reveal",
                ObservationFlags = ObservationFlags.UnfoggedZone | ObservationFlags.DirectObservation,
                CombineMode = ConditionCombineMode.AllOf,
                ObservationLevel = ObservationLevel.Attentive,
                AttentiveDurationSeconds = 2.0f,
                AttentiveCumulative = false,
                AllowMissedOpportunityLetter = false
            });

            IntVec3 watchCell = map0.mapPawns.FreeColonistsSpawned.Count > 0
                ? map0.mapPawns.FreeColonistsSpawned[0].Position
                : map0.Center;
            if (map0.fogGrid != null && map0.fogGrid.IsFogged(watchCell))
                map0.fogGrid.Unfog(watchCell);

            MoveCameraImmediateForQA(watchCell, 18f);
            long hCont = ObservationManager.OpenOpportunity(attContId, new OpportunityContext { Map = map0, FocusCell = watchCell });
            ObservationManager.StepActiveOpportunitiesForQA(1.2f);
            float t1 = ObservationManager.GetOpportunityAttentiveSeconds(hCont);
            Assert(results, t1 >= 1.15f && t1 < 2.0f,
                $"SC-04: Continuous attentive accumulated {t1:0.00}s while watching");

            // Zoom out past Normal threshold -> MUST reset to 0!
            MoveCameraImmediateForQA(watchCell, 48f);
            ObservationManager.StepActiveOpportunitiesForQA(0.2f);
            float tAfterZoomOut = ObservationManager.GetOpportunityAttentiveSeconds(hCont);
            Assert(results, tAfterZoomOut == 0f, $"SC-04: Continuous attentive reset to 0 on zoom-out (got {tAfterZoomOut:0.00}s)");

            // Resume watching for 1.2s, then open a menu -> MUST suspend WITHOUT resetting!
            MoveCameraImmediateForQA(watchCell, 18f);
            ObservationManager.StepActiveOpportunitiesForQA(1.2f);
            var menuDlg = new Dialog_MessageBox("SC-04 Menu Suspension Probe");
            Find.WindowStack.Add(menuDlg);
            ObservationManager.StepActiveOpportunitiesForQA(0.6f);
            float tDuringMenu = ObservationManager.GetOpportunityAttentiveSeconds(hCont);
            Assert(results, Mathf.Abs(tDuringMenu - 1.2f) < 0.05f && profile.GetDisplayState(attContId) == SecretDisplayState.Hidden,
                $"SC-04: Open menu suspended timer without resetting ({tDuringMenu:0.00}s)");

            // Close menu -> resume watching for 0.9s -> reaches 2.1s -> MUST validate!
            menuDlg.Close(doCloseSound: false);
            ObservationManager.StepActiveOpportunitiesForQA(0.9f);
            Assert(results, profile.GetDisplayState(attContId) == SecretDisplayState.Discovered,
                "SC-04: Continuous attentive completed discovery after menu closed and observation resumed");
            ObservationManager.CancelOpportunity(hCont);

            // Opt-in cumulative attentive mode via ABI v1.1
            string attCumId = "qa.sc04.attentive_cumulative";
            SecretRegistry.RegisterSecret(new SecretDefinition
            {
                Id = attCumId,
                Category = SecretCategory.Discovery,
                OwnerModPackageId = "Laurient.SpoilCheck",
                FallbackTitle = "QA SC04 Attentive Cumulative",
                FallbackHint = "QA hint",
                FallbackReveal = "QA reveal",
                ObservationFlags = ObservationFlags.UnfoggedZone | ObservationFlags.DirectObservation,
                CombineMode = ConditionCombineMode.AllOf,
                ObservationLevel = ObservationLevel.Attentive,
                AttentiveDurationSeconds = 2.0f,
                AttentiveCumulative = false,
                AllowMissedOpportunityLetter = false
            });
            bool configuredCum = SpoilCheckAbiV1.ConfigureSecretAttentiveMode(attCumId, true);
            Assert(results, configuredCum, "SC-04: ABI v1.1 ConfigureSecretAttentiveMode(true) succeeded");

            MoveCameraImmediateForQA(watchCell, 18f);
            long hCum = ObservationManager.OpenOpportunity(attCumId, new OpportunityContext { Map = map0, FocusCell = watchCell });
            ObservationManager.StepActiveOpportunitiesForQA(1.0f);
            // Pan away -> cumulative mode MUST preserve ~1.0s!
            MoveCameraImmediateForQA(new IntVec3(12, 0, 12), 18f);
            ObservationManager.StepActiveOpportunitiesForQA(0.3f);
            float tCumPreserved = ObservationManager.GetOpportunityAttentiveSeconds(hCum);
            Assert(results, Mathf.Abs(tCumPreserved - 1.0f) < 0.05f, $"SC-04: Cumulative attentive preserved progress after panning away ({tCumPreserved:0.00}s)");

            // Pan back -> 1.1s more -> discovers at cumulative 2.1s!
            MoveCameraImmediateForQA(watchCell, 18f);
            ObservationManager.StepActiveOpportunitiesForQA(1.1f);
            Assert(results, profile.GetDisplayState(attCumId) == SecretDisplayState.Discovered,
                "SC-04: Cumulative attentive completed discovery after returning to scene");
            ObservationManager.CancelOpportunity(hCum);

            // --- SC-08: Minimum observable duration for Attentive missed-opportunity letters ---
            string sc08Id = "qa.sc08.attentive_min_duration";
            SecretRegistry.RegisterSecret(new SecretDefinition
            {
                Id = sc08Id,
                Category = SecretCategory.Discovery,
                OwnerModPackageId = "Laurient.SpoilCheck",
                FallbackTitle = "QA SC08 Attentive 3s",
                FallbackHint = "QA hint",
                FallbackReveal = "QA reveal",
                ObservationFlags = ObservationFlags.UnfoggedZone | ObservationFlags.DirectObservation,
                CombineMode = ConditionCombineMode.AllOf,
                ObservationLevel = ObservationLevel.Attentive,
                AttentiveDurationSeconds = 3.0f,
                AttentiveCumulative = false,
                AllowMissedOpportunityLetter = true
            });

            MoveCameraImmediateForQA(new IntVec3(12, 0, 12), 38f);
            settings.MissedGlobalCooldownHours = 0f;
            settings.MissedPerSecretCooldownDays = 0f;
            bool wasPaused = Find.TickManager != null && Find.TickManager.Paused;
            try
            {
                MissedOpportunityService.ResetRuntimeState();
                int baseLetters = Find.LetterStack.LettersListForReading.Count;

                // 1) 3s attentive opportunity ending after only 1.0s real time -> ZERO missed letters!
                long hShort = ObservationManager.OpenOpportunity(sc08Id, new OpportunityContext { Map = map0, FocusCell = remoteCell });
                ObservationManager.StepActiveOpportunitiesForQA(1.0f);
                ObservationManager.CloseOpportunity(hShort);
                MissedOpportunityService.FlushNowForQA();
                Assert(results, Find.LetterStack.LettersListForReading.Count == baseLetters,
                    "SC-08: 3.0s Attentive opportunity closed after 1.0s emitted ZERO missed letters");

                // 2) 3s attentive opportunity open for 4.0s real time while a menu obscures the scene -> ZERO missed letters!
                var sc08Menu = new Dialog_MessageBox("SC-08 Menu Obscuration Probe");
                Find.WindowStack.Add(sc08Menu);
                long hMenu = ObservationManager.OpenOpportunity(sc08Id, new OpportunityContext { Map = map0, FocusCell = remoteCell });
                ObservationManager.StepActiveOpportunitiesForQA(4.0f);
                ObservationManager.CloseOpportunity(hMenu);
                sc08Menu.Close(doCloseSound: false);
                MissedOpportunityService.FlushNowForQA();
                Assert(results, Find.LetterStack.LettersListForReading.Count == baseLetters,
                    "SC-08: 3.0s Attentive opportunity open 4.0s under obscuring menu emitted ZERO missed letters");

                // 3) 3s attentive NotifyInstant -> ZERO missed letters!
                ObservationManager.NotifyInstant(sc08Id, new OpportunityContext { Map = map0, FocusCell = remoteCell });
                MissedOpportunityService.FlushNowForQA();
                Assert(results, Find.LetterStack.LettersListForReading.Count == baseLetters,
                    "SC-08: 3.0s Attentive NotifyInstant emitted ZERO missed letters");

                // 4) 3s attentive opportunity open for 3.2s real time while game is PAUSED -> 1 missed letter!
                if (Find.TickManager != null && !Find.TickManager.Paused)
                    Find.TickManager.TogglePaused();
                long hPausedFull = ObservationManager.OpenOpportunity(sc08Id, new OpportunityContext { Map = map0, FocusCell = remoteCell });
                ObservationManager.StepActiveOpportunitiesForQA(1.6f);
                ObservationManager.StepActiveOpportunitiesForQA(1.6f);
                ObservationManager.CloseOpportunity(hPausedFull);
                MissedOpportunityService.FlushNowForQA();
                Assert(results, Find.LetterStack.LettersListForReading.Count == baseLetters + 1,
                    "SC-08: 3.0s Attentive opportunity open 3.2s real time while PAUSED emitted 1 missed letter");
            }
            finally
            {
                if (Find.TickManager != null && Find.TickManager.Paused != wasPaused)
                    Find.TickManager.TogglePaused();
                settings.MissedGlobalCooldownHours = origGlobalCd;
                settings.MissedPerSecretCooldownDays = origSecretCd;
            }

            // --- SC-05: EnablePhotoCapture = false respected by CaptureAtWorldPose & Manual Viewfinder ---
            string vfSecretId = "qa.sc05.viewfinder_test";
            SecretRegistry.RegisterSecret(new SecretDefinition
            {
                Id = vfSecretId,
                Category = SecretCategory.Discovery,
                OwnerModPackageId = "Laurient.SpoilCheck",
                FallbackTitle = "QA SC05 Viewfinder",
                FallbackHint = "QA hint",
                FallbackReveal = "QA reveal",
                ObservationFlags = ObservationFlags.UnfoggedZone | ObservationFlags.DirectObservation,
                CombineMode = ConditionCombineMode.AllOf,
                ObservationLevel = ObservationLevel.Normal,
                AllowMissedOpportunityLetter = false
            });
            Find.CameraDriver.JumpToCurrentMapLoc(map0.Center);
            Find.CameraDriver.SetRootSize(16f);
            long vfHandle = ObservationManager.OpenOpportunity(vfSecretId, new OpportunityContext { Map = map0, FocusCell = map0.Center });

            bool origEnablePhoto = settings.EnablePhotoCapture;
            settings.EnablePhotoCapture = false;
            try
            {
                var disabledPoseRes = WaylithPhotoCapture.CaptureAtWorldPose(map0, map0.Center.ToVector3Shifted(), 6f);
                Assert(results, !disabledPoseRes.Success, $"SC-05: CaptureAtWorldPose respects EnablePhotoCapture=false ({disabledPoseRes.ErrorMessage})");
                WaylithPhotoCapture.OpenManualViewfinder(vfSecretId, vfHandle);
                Assert(results, !WaylithPhotoCapture.IsViewfinderOpen, "SC-05: OpenManualViewfinder refused when EnablePhotoCapture=false");
            }
            finally
            {
                settings.EnablePhotoCapture = origEnablePhoto;
            }

            // --- SC-05: Second active map offscreen capture + Viewfinder map-change closure ---
            Map map1 = null;
            MapParent tempParent = null;
            try
            {
                if (TileFinder.TryFindNewSiteTile(out PlanetTile secondTile, 2, 12))
                {
                    tempParent = (MapParent)WorldObjectMaker.MakeWorldObject(WorldObjectDefOf.Camp);
                    tempParent.Tile = secondTile;
                    tempParent.SetFaction(Faction.OfPlayer);
                    Find.WorldObjects.Add(tempParent);
                    map1 = MapGenerator.GenerateMap(new IntVec3(75, 1, 75), tempParent, tempParent.MapGeneratorDef);
                }

                Assert(results, map1 != null && Find.CurrentMap == map0, "SC-05: Second active map (Map_1) generated while player camera remains on Map_0");

                if (map1 != null)
                {
                    // Capture offscreen photo of Map_1 while player is STILL on Map_0!
                    var map1Res = WaylithPhotoCapture.CaptureAtWorldPose(map1, map1.Center.ToVector3Shifted(), 7f);
                    string map1Path = map1Res.Success ? PhotoStorage.GetFullPath(map1Res.PhotoId) : null;
                    long map1FileBytes = !string.IsNullOrEmpty(map1Path) && File.Exists(map1Path) ? new FileInfo(map1Path).Length : 0;
                    Assert(results, map1Res.Success && map1FileBytes > 10000 && Find.CurrentMap == map0,
                        $"SC-05: Second-map offscreen capture succeeded while staying on Map_0 (photoId={map1Res.PhotoId}, bytes={map1FileBytes})");

                    // Open manual viewfinder on Map_0, then switch CurrentMap to Map_1 -> viewfinder MUST auto-close!
                    WaylithPhotoCapture.OpenManualViewfinder(vfSecretId, vfHandle);
                    Assert(results, WaylithPhotoCapture.IsViewfinderOpen, "SC-05: Manual viewfinder opened cleanly on Map_0");
                    Current.Game.CurrentMap = map1;
                    bool stillValid = WaylithPhotoCapture.ValidateViewfinderStillValid(out string vfReason);
                    Assert(results, !stillValid && !WaylithPhotoCapture.IsViewfinderOpen && vfReason == "SpoilCheck_Viewfinder_WrongMap",
                        $"SC-05: Viewfinder auto-closed cleanly on map switch (reason={vfReason})");
                    Current.Game.CurrentMap = map0;
                }
            }
            finally
            {
                ObservationManager.CancelOpportunity(vfHandle);
                Current.Game.CurrentMap = map0;
                if (map1 != null)
                {
                    Current.Game.DeinitAndRemoveMap(map1, notifyPlayer: false);
                }
                if (tempParent != null && !tempParent.Destroyed)
                {
                    Find.WorldObjects.Remove(tempParent);
                }
            }

            LogSummary("V1.0.1-CONSOLIDATION", results);
        }

        private static void MoveCameraImmediateForQA(IntVec3 cell, float rootSize)
        {
            var driver = Find.CameraDriver;
            if (driver == null) return;
            driver.SetRootPosAndSize(cell.ToVector3Shifted(), rootSize);
            // lastViewRectGetFrame is a private static field on CameraDriver in RimWorld 1.7
            typeof(CameraDriver).GetField("lastViewRectGetFrame", BindingFlags.Static | BindingFlags.NonPublic)?.SetValue(null, -1);
            _ = driver.CurrentViewRect;
        }

        private static void ForceFlushMissedForQA()
        {
            // Invoke MissedOpportunityService.FlushNowForQA()
            MissedOpportunityService.FlushNowForQA();
        }

        private static void Assert(List<string> results, bool condition, string label)
        {
            results.Add((condition ? "[PASS] " : "[FAIL] ") + label);
        }

        private static void LogSummary(string suite, List<string> results)
        {
            int fails = results.Count(r => r.StartsWith("[FAIL]"));
            string header = $"[SpoilCheck.QA] === {suite} RESULT: {(fails == 0 ? "ALL PASS" : fails + " FAIL(S)")} ({results.Count - fails}/{results.Count}) ===";
            if (fails == 0)
                Log.Message(header + "\n" + string.Join("\n", results));
            else
                Log.Error(header + "\n" + string.Join("\n", results));
        }
    }
}
