#if SPOILCHECK_QA
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using LudeonTK;
using RimWorld;
using RimWorld.Planet;
using SpoilCheck.Api;
using SpoilCheck.Compat;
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

        [DebugAction("SpoilCheck QA", "V1.1-A: Verify Guide Loot Stats (0/25/100/200/500% x 5 Core Tables)", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void RunV11_GuideLootStatistics()
        {
            var results = new List<string>();
            var map = Find.CurrentMap;
            var settings = SpoilCheckMod.Settings;
            var guideDef = UniversalGuideService.GuideDef;

            UniversalGuideLootController.EnsureBaselinesCaptured();
            Assert(results, UniversalGuideLootController.TrackedProbabilityEntryCount == 3,
                $"V1.1-A: Exclusivity & deduplication captured exactly 3 probability entries (got {UniversalGuideLootController.TrackedProbabilityEntryCount})");
            Assert(results, UniversalGuideLootController.TrackedWeightEntryCount == 2,
                $"V1.1-A: Exclusivity & deduplication captured exactly 2 weight entries (got {UniversalGuideLootController.TrackedWeightEntryCount})");

            // Verify outer multi-item reward container in Reward_ItemsStandard is NOT mutated at 0%
            var rewardDef = DefDatabase<ThingSetMakerDef>.GetNamedSilentFail("Reward_ItemsStandard");
            var rewardSum = rewardDef?.root as ThingSetMaker_Sum;
            float outerBaseChance = rewardSum != null && rewardSum.options.Count > 0 ? rewardSum.options[0].chance : -1f;

            // Verify existing spawned guide is NEVER modified or removed when setting 0%
            Thing existingGuide = null;
            if (map != null && guideDef != null)
            {
                existingGuide = ThingMaker.MakeThing(guideDef);
                GenSpawn.Spawn(existingGuide, map.Center, map);
            }

            float origFreq = settings.UniversalGuideLootFrequencyPercent;
            try
            {
                // 1. Non-cumulativeness check across repeated cycles: 100 -> 500 -> 25 -> 0 -> 100
                UniversalGuideLootController.ApplyFrequencyPercent(500f);
                UniversalGuideLootController.ApplyFrequencyPercent(25f);
                UniversalGuideLootController.ApplyFrequencyPercent(0f);

                float outerAtZero = rewardSum != null && rewardSum.options.Count > 0 ? rewardSum.options[0].chance : -1f;
                Assert(results, Mathf.Abs(outerAtZero - outerBaseChance) < 0.0001f,
                    $"V1.1-A: Multi-item container Reward_ItemsStandard outer chance untouched at 0% ({outerAtZero:0.###} == {outerBaseChance:0.###})");
                Assert(results, existingGuide != null && existingGuide.Spawned && !existingGuide.Destroyed && existingGuide.stackCount == 1,
                    "V1.1-A: Existing spawned Universal Guide untouched when frequency set to 0%");

                UniversalGuideLootController.ApplyFrequencyPercent(100f);
                bool templeOk = UniversalGuideLootController.TryGetBaselineInfo("MapGen_AncientTempleContents", out float tBase, out float tCur, out _);
                bool rewardOk = UniversalGuideLootController.TryGetBaselineInfo("Reward_ItemsStandard", out float rBase, out float rCur, out _);
                Assert(results, templeOk && Mathf.Abs(tBase - tCur) < 0.00001f && rewardOk && Mathf.Abs(rBase - rCur) < 0.00001f,
                    $"V1.1-A: Zero cumulative drift after 100->500->25->0->100 cycles (temple={tCur:0.###}/{tBase:0.###}, reward={rCur:0.###}/{rBase:0.###})");

                // 2. Statistical roll validation across ALL 5 Core loot tables at 0%, 25%, 100%, 200%, 500%
                const int rollsPerTier = 2000;
                float[] tiers = { 0f, 25f, 100f, 200f, 500f };
                string[] tableNames =
                {
                    "MapGen_AncientTempleContents",
                    "MapGen_DefaultStockpile",
                    "MapGen_PrisonCellStockpile",
                    "MapGen_AncientComplexRoomLoot_Default",
                    "Reward_ItemsStandard"
                };

                foreach (string tableName in tableNames)
                {
                    var def = DefDatabase<ThingSetMakerDef>.GetNamedSilentFail(tableName);
                    if (def == null)
                    {
                        Assert(results, false, $"V1.1-A: Core loot table '{tableName}' missing");
                        continue;
                    }

                    int[] hits = new int[tiers.Length];
                    ThingSetMakerParams parms = def.debugParams;
                    // For Reward_ItemsStandard, capture vanilla ThingSetMaker_MarketValue children so we can advance
                    // their internal nextSeed each roll and avoid vanilla RimWorld's known nextSeed deadlock when
                    // ThingSetMaker_Sum passes min=0 into a 10,000-roll synthetic loop.
                    List<ThingSetMaker_MarketValue> rewardMvChildren = null;
                    FieldInfo nextSeedField = null;
                    if (tableName == "Reward_ItemsStandard")
                    {
                        parms.totalMarketValueRange = new FloatRange(1200f, 2500f);
                        nextSeedField = typeof(ThingSetMaker_MarketValue).GetField("nextSeed", BindingFlags.Instance | BindingFlags.NonPublic);
                        if (nextSeedField != null && def.root is ThingSetMaker_Sum rSum && rSum.options != null)
                        {
                            rewardMvChildren = new List<ThingSetMaker_MarketValue>();
                            for (int oi = 0; oi < rSum.options.Count; oi++)
                            {
                                if (rSum.options[oi]?.thingSetMaker is ThingSetMaker_RandomOption rRand && rRand.options != null)
                                {
                                    for (int ri = 0; ri < rRand.options.Count; ri++)
                                    {
                                        if (rRand.options[ri]?.thingSetMaker is ThingSetMaker_MarketValue mv)
                                            rewardMvChildren.Add(mv);
                                    }
                                }
                            }
                        }
                    }

                    for (int ti = 0; ti < tiers.Length; ti++)
                    {
                        UniversalGuideLootController.ApplyFrequencyPercent(tiers[ti]);
                        int found = 0;
                        for (int r = 0; r < rollsPerTier; r++)
                        {
                            if (rewardMvChildren != null && nextSeedField != null)
                            {
                                for (int mi = 0; mi < rewardMvChildren.Count; mi++)
                                {
                                    int curSeed = (int)nextSeedField.GetValue(rewardMvChildren[mi]);
                                    nextSeedField.SetValue(rewardMvChildren[mi], curSeed + 1);
                                }
                            }

                            var generated = def.root.Generate(parms);
                            bool hasGuide = false;
                            for (int g = 0; g < generated.Count; g++)
                            {
                                var thing = generated[g];
                                if (thing != null && thing.def == guideDef)
                                    hasGuide = true;
                                if (thing != null && !thing.Destroyed)
                                    thing.Destroy(DestroyMode.Vanish);
                            }
                            if (hasGuide) found++;
                        }
                        hits[ti] = found;
                    }

                    bool zeroClean = hits[0] == 0;
                    bool monotonic = hits[0] < hits[1] && hits[1] < hits[2] && hits[2] < hits[3] && hits[3] < hits[4];
                    // Note: Reward_ItemsStandard has large total weight; allow strict 0 < 25% < 100% < 200% < 500% across N=2000
                    Assert(results, zeroClean,
                        $"V1.1-A [{tableName}] 0% generated strictly 0 guides ({hits[0]}/{rollsPerTier})");
                    Assert(results, monotonic,
                        $"V1.1-A [{tableName}] monotonic across {rollsPerTier} rolls: 0%={hits[0]}, 25%={hits[1]} ({100f * hits[1] / rollsPerTier:0.0}%), 100%={hits[2]} ({100f * hits[2] / rollsPerTier:0.0}%), 200%={hits[3]} ({100f * hits[3] / rollsPerTier:0.0}%), 500%={hits[4]} ({100f * hits[4] / rollsPerTier:0.0}%)");
                }
            }
            finally
            {
                if (existingGuide != null && !existingGuide.Destroyed)
                    existingGuide.Destroy(DestroyMode.Vanish);
                settings.UniversalGuideLootFrequencyPercent = origFreq;
                UniversalGuideLootController.ApplyFrequencyPercent(origFreq);
            }

            LogSummary("V1.1-LOOT-STATS", results);
        }

        [DebugAction("SpoilCheck QA", "V1.1-BC: Verify Options v1.2, Migration, AnyRequiredMods, Prereqs & Diagnostics", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void RunV11_OptionsConditionsAndDiagnostics()
        {
            var results = new List<string>();
            var map0 = Find.CurrentMap;
            var profile = ProfileManager.LocalProfile;
            var globalProfile = ProfileManager.GlobalProfile;
            var settings = SpoilCheckMod.Settings;

            // --- T11: Volet B — v1.2 Secret Options (bounds, types, presets, resets, formatting, voluntary migration) ---
            string modId = "qa.v11.optmod";
            string secUnlocked = "qa.v11.sec_unlocked";
            string secLocked = "qa.v11.sec_locked";
            SecretRegistry.RegisterSecret(new SecretDefinition
            {
                Id = secUnlocked,
                Category = SecretCategory.Discovery,
                OwnerModPackageId = modId,
                FallbackTitle = "QA V11 Unlocked Secret",
                FallbackHint = "H",
                FallbackReveal = "R",
                AllowMissedOpportunityLetter = false
            });
            SecretRegistry.RegisterSecret(new SecretDefinition
            {
                Id = secLocked,
                Category = SecretCategory.Discovery,
                OwnerModPackageId = modId,
                FallbackTitle = "QA V11 Locked Secret",
                FallbackHint = "H",
                FallbackReveal = "R",
                AllowMissedOpportunityLetter = false
            });

            string optFloat = "qa.v11.opt_float";
            string optInt = "qa.v11.opt_int";
            string optBool = "qa.v11.opt_bool";
            string optStr = "qa.v11.opt_str";
            string optLocked = "qa.v11.opt_locked";

            SecretRegistry.RegisterOption(new SecretOptionDefinition
            {
                OptionId = optFloat, ModPackageId = modId, FallbackLabel = "Float Opt",
                ValueType = typeof(float), DefaultValue = 0.15f, RequiredSecretIds = new List<string> { secUnlocked }
            });
            SecretOptionsEngine.ConfigureOptionMetadata(optFloat, hasRange: true, minValue: 0.05f, maxValue: 1.0f, step: 0.05f, displayMode: FloatDisplayMode.PercentRatio);

            SecretRegistry.RegisterOption(new SecretOptionDefinition
            {
                OptionId = optInt, ModPackageId = modId, FallbackLabel = "Int Opt",
                ValueType = typeof(int), DefaultValue = 4, RequiredSecretIds = new List<string> { secUnlocked }
            });
            SecretOptionsEngine.ConfigureOptionMetadata(optInt, hasRange: true, minValue: 2f, maxValue: 20f, step: 2f, displayMode: FloatDisplayMode.Raw);

            SecretRegistry.RegisterOption(new SecretOptionDefinition
            {
                OptionId = optBool, ModPackageId = modId, FallbackLabel = "Bool Opt",
                ValueType = typeof(bool), DefaultValue = false, RequiredSecretIds = new List<string> { secUnlocked }
            });
            SecretRegistry.RegisterOption(new SecretOptionDefinition
            {
                OptionId = optStr, ModPackageId = modId, FallbackLabel = "String Opt",
                ValueType = typeof(string), DefaultValue = "base", RequiredSecretIds = new List<string> { secUnlocked }
            });
            SecretRegistry.RegisterOption(new SecretOptionDefinition
            {
                OptionId = optLocked, ModPackageId = modId, FallbackLabel = "Locked Opt",
                ValueType = typeof(float), DefaultValue = 15f, RequiredSecretIds = new List<string> { secLocked }
            });
            SecretOptionsEngine.ConfigureOptionMetadata(optLocked, hasRange: true, minValue: 5f, maxValue: 100f, step: 5f, displayMode: FloatDisplayMode.PercentDirect);

            // Reset states: secUnlocked = Discovered, secLocked = Hidden
            var rU = profile.GetOrCreateRecord(secUnlocked);
            rU.NaturallyDiscovered = true;
            rU.VoluntarilySpoiled = false;
            var rL = profile.GetOrCreateRecord(secLocked);
            rL.NaturallyDiscovered = false;
            rL.VoluntarilySpoiled = false;
            rL.HintUnlocked = false;
            profile.SetOptionRaw(optFloat, null);
            profile.SetOptionRaw(optInt, null);
            profile.SetOptionRaw(optBool, null);
            profile.SetOptionRaw(optStr, null);
            profile.SetOptionRaw(optLocked, null);
            SecretOptionsEngine.ClearReportedStandaloneValuesForQA();

            // 1. Locked option protection
            Assert(results, !SpoilCheckAbiV1.SetUnlockedFloat(optLocked, 80f) && Mathf.Abs(SpoilCheckAbiV1.GetEffectiveFloat(optLocked, 15f) - 15f) < 0.001f,
                "T11: SetUnlockedFloat rejected on locked option; effective value stays modDefault (15)");
            Assert(results, !SpoilCheckAbiV1.ResetUnlockedOption(optLocked),
                "T11: ResetUnlockedOption returns false on locked option");

            // 2. Type safety, NaN/Infinity rejection, bounds clamping & step snapping
            Assert(results, !SpoilCheckAbiV1.SetUnlockedInt(optFloat, 5),
                "T11: Wrong type (SetUnlockedInt on float option) rejected");
            Assert(results, !SpoilCheckAbiV1.SetUnlockedFloat(optFloat, float.NaN) && !SpoilCheckAbiV1.SetUnlockedFloat(optFloat, float.PositiveInfinity),
                "T11: NaN and Infinity rejected on SetUnlockedFloat");
            Assert(results, SpoilCheckAbiV1.SetUnlockedFloat(optFloat, 2.5f) && Mathf.Abs(SpoilCheckAbiV1.GetEffectiveFloat(optFloat, 0.15f) - 1.0f) < 0.001f,
                "T11: Out-of-range float clamped to max (1.0)");
            Assert(results, SpoilCheckAbiV1.SetUnlockedFloat(optFloat, 0.23f) && Mathf.Abs(SpoilCheckAbiV1.GetEffectiveFloat(optFloat, 0.15f) - 0.25f) < 0.001f,
                "T11: Float snapped to declared step 0.05 (0.23 -> 0.25)");
            Assert(results, SpoilCheckAbiV1.SetUnlockedInt(optInt, 7) && SpoilCheckAbiV1.GetEffectiveInt(optInt, 4) == 8,
                "T11: Int snapped to declared step 2 (7 -> 8)");
            Assert(results, SpoilCheckAbiV1.SetUnlockedBool(optBool, true) && SpoilCheckAbiV1.GetEffectiveBool(optBool, false),
                "T11: SetUnlockedBool updated unlocked option");
            Assert(results, SpoilCheckAbiV1.SetUnlockedString(optStr, "preset_hard") && SpoilCheckAbiV1.GetEffectiveString(optStr, "base") == "preset_hard",
                "T11: SetUnlockedString updated unlocked option");

            // 3. ResetUnlockedOptionsForMod resets ONLY unlocked options (4 unlocked, 1 locked skipped)
            int resetCount = SpoilCheckAbiV1.ResetUnlockedOptionsForMod(modId);
            Assert(results, resetCount == 4 &&
                            Mathf.Abs(SpoilCheckAbiV1.GetEffectiveFloat(optFloat, 0.15f) - 0.15f) < 0.001f &&
                            SpoilCheckAbiV1.GetEffectiveInt(optInt, 4) == 4 &&
                            !SpoilCheckAbiV1.GetEffectiveBool(optBool, false) &&
                            SpoilCheckAbiV1.GetEffectiveString(optStr, "base") == "base",
                $"T11: ResetUnlockedOptionsForMod reset 4 unlocked options to mod defaults (got {resetCount})");

            // 4. Voluntary standalone migration + sober locked notice + profile isolation
            SpoilCheckAbiV1.ReportStandaloneOptionValue(optLocked, "75");
            SpoilCheckAbiV1.ReportStandaloneOptionValue(optFloat, "0.62"); // snaps to 0.60 on import
            SpoilCheckAbiV1.ReportStandaloneOptionValue(optInt, "15");     // snaps to 16 on import
            Assert(results, SecretOptionsEngine.HasLockedStandaloneCustomizations(modId, profile),
                "T11: Locked standalone customization triggers sober non-revealing notice");
            Assert(results, !SpoilCheckAbiV1.TryImportStandaloneOption(optLocked, "75"),
                "T11: Voluntary standalone import REFUSED on locked option");
            Assert(results, SecretOptionsEngine.CountImportableUnlockedStandaloneOptions(modId, profile) == 2,
                "T11: CountImportableUnlockedStandaloneOptions reports 2 unlocked importable options");

            string globalBefore = globalProfile.TryGetOptionRaw(optFloat, out var gRaw) ? gRaw : null;
            int imported = SpoilCheckAbiV1.ImportUnlockedStandaloneOptionsForMod(modId);
            string globalAfter = globalProfile.TryGetOptionRaw(optFloat, out var gRaw2) ? gRaw2 : null;
            Assert(results, imported == 2 &&
                            Mathf.Abs(SpoilCheckAbiV1.GetEffectiveFloat(optFloat, 0.15f) - 0.60f) < 0.001f &&
                            SpoilCheckAbiV1.GetEffectiveInt(optInt, 4) == 16 &&
                            Mathf.Abs(SpoilCheckAbiV1.GetEffectiveFloat(optLocked, 15f) - 15f) < 0.001f &&
                            globalBefore == globalAfter,
                $"T11: Grouped voluntary import imported {imported} unlocked options with bounds/step clamping, kept locked at default, and did not touch Global profile");

            // 5. All 4 FloatDisplayModes formatting check
            string fRaw = SecretOptionsEngine.FormatFloatLocalized(1.5f, FloatDisplayMode.Raw, "0.#", " u");
            string fRatio = SecretOptionsEngine.FormatFloatLocalized(0.15f, FloatDisplayMode.PercentRatio, "0");
            string fDirect = SecretOptionsEngine.FormatFloatLocalized(15f, FloatDisplayMode.PercentDirect, "0");
            string fMult = SecretOptionsEngine.FormatFloatLocalized(1.5f, FloatDisplayMode.Multiplier, "0.#");
            Assert(results, fRaw.Contains("1") && fRatio.Contains("15") && fRatio.Contains("%") &&
                            fDirect.Contains("15") && fDirect.Contains("%") &&
                            fMult.Contains("1") && (fMult.Contains("x") || fMult.Contains("×")),
                $"T11: Localized 4-mode float formatting verified (Raw='{fRaw}', PercentRatio='{fRatio}', PercentDirect='{fDirect}', Multiplier='{fMult}')");

            // --- T12: Volet C — AnyRequiredMods, PrerequisiteFlags, and Active Opportunity Diagnostics ---
            string anyOkId = "qa.v11.anyreq_ok";
            string anyMissId = "qa.v11.anyreq_missing";
            string anyInterId = "qa.v11.anyreq_interaction";

            SecretRegistry.RegisterSecret(new SecretDefinition
            {
                Id = anyOkId, Category = SecretCategory.Discovery, OwnerModPackageId = modId,
                FallbackTitle = "AnyReq OK", FallbackHint = "H", FallbackReveal = "R",
                RequiredModPackageIds = new List<string> { "ludeon.rimworld" },
                AnyRequiredModPackageIds = new List<string> { "fake.missing.variant", "Laurient.SpoilCheck" }
            });
            SecretRegistry.RegisterSecret(new SecretDefinition
            {
                Id = anyMissId, Category = SecretCategory.Discovery, OwnerModPackageId = modId,
                FallbackTitle = "AnyReq Missing", FallbackHint = "H", FallbackReveal = "R",
                AnyRequiredModPackageIds = new List<string> { "fake.missing.a", "fake.missing.b" }
            });
            SecretRegistry.RegisterSecret(new SecretDefinition
            {
                Id = anyInterId, Category = SecretCategory.Interaction, OwnerModPackageId = modId,
                FallbackTitle = "AnyReq Interaction", FallbackHint = "H", FallbackReveal = "R",
                RelatedModPackageIds = new List<string> { "ludeon.rimworld", "fake.missing.variant", "Laurient.SpoilCheck" },
                AnyRequiredModPackageIds = new List<string> { "fake.missing.variant", "Laurient.SpoilCheck" }
            });

            var missRec = profile.GetOrCreateRecord(anyMissId);
            missRec.NaturallyDiscovered = true;

            Assert(results, SecretRegistry.IsSecretAvailable(SecretRegistry.TryGetSecret(anyOkId)),
                "T12: AnyRequiredMods available when 1 of 2 OR mods is active");
            Assert(results, !SecretRegistry.IsSecretAvailable(SecretRegistry.TryGetSecret(anyMissId)) &&
                            !SecretRegistry.GetAvailableSecrets().Any(s => s.Id == anyMissId),
                "T12: AnyRequiredMods unavailable and excluded from progression when 0 of 2 OR mods active");
            Assert(results, SecretRegistry.IsSecretAvailable(SecretRegistry.TryGetSecret(anyInterId)),
                "T12: Interaction with RelatedMods inside AnyRequiredMods uses OR rule among those variants");

            // History preservation when dependency returns
            SecretRegistry.ConfigureSecretAnyRequiredMods(anyMissId, new[] { "fake.missing.a", "ludeon.rimworld" });
            Assert(results, SecretRegistry.IsSecretAvailable(SecretRegistry.TryGetSecret(anyMissId)) &&
                            profile.GetDisplayState(anyMissId) == SecretDisplayState.Discovered,
                "T12: Re-enabling an AnyRequiredMod restores availability AND preserves saved Discovered history");

            // Explicit PrerequisiteFlags (UnfoggedZone | CustomPredicate) + AnyOf (ColonistInvolved | DirectObservation)
            string prereqId = "qa.v11.prereqs_anyof";
            SecretRegistry.RegisterSecret(new SecretDefinition
            {
                Id = prereqId, Category = SecretCategory.Discovery, OwnerModPackageId = modId,
                FallbackTitle = "Prereqs + AnyOf", FallbackHint = "H", FallbackReveal = "R",
                PrerequisiteFlags = ObservationFlags.UnfoggedZone | ObservationFlags.CustomPredicate,
                ObservationFlags = ObservationFlags.ColonistInvolved | ObservationFlags.DirectObservation,
                CombineMode = ConditionCombineMode.AnyOf,
                ObservationLevel = ObservationLevel.Normal,
                AllowMissedOpportunityLetter = true
            });

            var prRec = profile.GetOrCreateRecord(prereqId);
            prRec.NaturallyDiscovered = false;
            prRec.VoluntarilySpoiled = false;
            prRec.EncounteredInGame = false;

            IntVec3 farCell = new IntVec3(map0.Size.x - 15, 0, map0.Size.z - 15);
            if (map0.fogGrid != null && map0.fogGrid.IsFogged(farCell))
                map0.fogGrid.Unfog(farCell);
            MoveCameraImmediateForQA(new IntVec3(12, 0, 12), 38f);
            Pawn colonist = map0.mapPawns.FreeColonistsSpawned.Count > 0 ? map0.mapPawns.FreeColonistsSpawned[0] : null;

            float origGlobalCd = settings.MissedGlobalCooldownHours;
            float origSecretCd = settings.MissedPerSecretCooldownDays;
            settings.MissedGlobalCooldownHours = 0f;
            settings.MissedPerSecretCooldownDays = 0f;
            try
            {
                MissedOpportunityService.ResetRuntimeState();
                int beforeLetters = Find.LetterStack.LettersListForReading.Count;

                // A) CustomPredicate == false even with ColonistInvolved -> MUST NOT discover AND emit 0 missed letters!
                long hp1 = ObservationManager.OpenOpportunity(prereqId, new OpportunityContext
                {
                    Map = map0, FocusCell = farCell,
                    Subjects = colonist != null ? new List<Thing> { colonist } : new List<Thing>(),
                    CustomPredicate = () => false
                });
                ObservationManager.CloseOpportunity(hp1);
                MissedOpportunityService.FlushNowForQA();
                Assert(results, profile.GetDisplayState(prereqId) == SecretDisplayState.Hidden &&
                                Find.LetterStack.LettersListForReading.Count == beforeLetters,
                    "T12: PrerequisiteFlags(CustomPredicate=false) blocked AnyOf(ColonistInvolved) AND emitted 0 missed letters");

                // B) CustomPredicate == true, no colonist, offscreen -> fails discovery & emits 1 missed letter
                long hp2 = ObservationManager.OpenOpportunity(prereqId, new OpportunityContext
                {
                    Map = map0, FocusCell = farCell, Subjects = new List<Thing>(), CustomPredicate = () => true
                });
                ObservationManager.CloseOpportunity(hp2);
                MissedOpportunityService.FlushNowForQA();
                Assert(results, profile.GetDisplayState(prereqId) == SecretDisplayState.Hidden &&
                                Find.LetterStack.LettersListForReading.Count == beforeLetters + 1,
                    "T12: PrerequisiteFlags(CustomPredicate=true) with missed observation emitted 1 missed letter");

                // C) Active opportunity diagnostics (GetActiveOpportunityCount & GetActiveOpportunitySecretIds)
                int baseCount = SpoilCheckAbiV1.GetActiveOpportunityCount(modId);
                long d1 = ObservationManager.OpenOpportunity(prereqId, new OpportunityContext { Map = map0, FocusCell = farCell, CustomPredicate = () => false });
                long d2 = ObservationManager.OpenOpportunity(anyOkId, new OpportunityContext { Map = map0, FocusCell = farCell });
                int openCount = SpoilCheckAbiV1.GetActiveOpportunityCount(modId);
                string[] openIds = SpoilCheckAbiV1.GetActiveOpportunitySecretIds(modId);
                ObservationManager.CancelOpportunity(d1);
                ObservationManager.CancelOpportunity(d2);
                int closedCount = SpoilCheckAbiV1.GetActiveOpportunityCount(modId);
                Assert(results, baseCount == 0 && openCount == 2 && openIds.Contains(prereqId) && openIds.Contains(anyOkId) && closedCount == 0,
                    $"T12: Active opportunity diagnostics accurate (before={baseCount}, open={openCount}, afterCancel={closedCount})");

                // D) CustomPredicate == true + ColonistInvolved (even offscreen) -> discovers!
                if (colonist != null)
                {
                    long hp3 = ObservationManager.OpenOpportunity(prereqId, new OpportunityContext
                    {
                        Map = map0, FocusCell = farCell,
                        Subjects = new List<Thing> { colonist },
                        CustomPredicate = () => true
                    });
                    ObservationManager.CancelOpportunity(hp3);
                    Assert(results, profile.GetDisplayState(prereqId) == SecretDisplayState.Discovered,
                        "T12: PrerequisiteFlags(UnfoggedZone|CustomPredicate=true) + AnyOf(ColonistInvolved) validated discovery offscreen");
                }
            }
            finally
            {
                settings.MissedGlobalCooldownHours = origGlobalCd;
                settings.MissedPerSecretCooldownDays = origSecretCd;
            }

            LogSummary("V1.1-OPTIONS-CONDITIONS-DIAG", results);
        }

        private sealed class FakeLegacyBridgeV10
        {
            public const int ExpectedAbiMajorVersion = 1;
            public const int MinAbiMinorVersion = 0;
            private static int status = 1; // Active
            public static void Touch() { _ = status; }
        }

        private sealed class FakeLegacyBridgeV11
        {
            public const int ExpectedAbiMajorVersion = 1;
            public const int MinAbiMinorVersion = 1;
            private static int status = 1; // Active
            public static void RegisterPhotoVisualDrawer(string p, Action<Map, CellRect> d) { _ = status; }
        }

        private sealed class FakeFutureBridgeV20
        {
            public const int ExpectedAbiMajorVersion = 2;
            public const int MinAbiMinorVersion = 0;
            private static int status = 4; // IncompatibleVersion
            public static void Touch() { _ = status; }
        }

        private sealed class FakeObsoleteBridgeV0
        {
            public const int ExpectedAbiMajorVersion = 0;
            public const int MinAbiMinorVersion = 0;
            private static int status = 4; // IncompatibleVersion
            public static void Touch() { _ = status; }
        }

        [DebugAction("SpoilCheck QA", "V1.1-G: Verify Mod Compatibility Manager, Persistence & Privacy", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void RunV11_CompatibilityManagerQA()
        {
            var results = new List<string>();
            var settings = SpoilCheckMod.Settings;
            var savedDismissed = settings.DismissedCompatWarningKeys != null
                ? new List<string>(settings.DismissedCompatWarningKeys)
                : new List<string>();

            try
            {
                ModCompatibilityManager.EnsureLegacyScanCompleted();
                var initialEntries = ModCompatibilityManager.GetAllEntriesSorted();
                bool alphaDetected = initialEntries.Any(e => e.ModPackageId == "spoilcheck.demo.alpha" && e.Status == ModCompatStatus.Compatible);
                bool noInitialProblems = initialEntries.All(e => !e.IsProblematic);
                Assert(results, alphaDetected && initialEntries.Count >= 4,
                    $"T14: Active v1.2 demo/example integrations detected as Compatible (count={initialEntries.Count})");
                Assert(results, noInitialProblems,
                    "T14: Zero false incompatibility warnings among supported active integrations");

                // 1. Legacy bridge detection: v1.0 & v1.1 MUST be classified Compatible (NEVER incompatible!)
                var leg10 = ModCompatibilityManager.InspectLegacyBridgeTypeForQA("qa.legacy.v10", "Legacy V1.0 Mod", typeof(FakeLegacyBridgeV10));
                var leg11 = ModCompatibilityManager.InspectLegacyBridgeTypeForQA("qa.legacy.v11", "Legacy V1.1 Mod", typeof(FakeLegacyBridgeV11));
                var fut20 = ModCompatibilityManager.InspectLegacyBridgeTypeForQA("qa.future.v20", "Future V2.0 Mod", typeof(FakeFutureBridgeV20));
                var obs0 = ModCompatibilityManager.InspectLegacyBridgeTypeForQA("qa.obsolete.v0", "Obsolete V0 Mod", typeof(FakeObsoleteBridgeV0));

                Assert(results, leg10 != null && leg10.Status == ModCompatStatus.Compatible && leg10.BridgeVersion.StartsWith("1.0"),
                    $"T14: Legacy v1.0 bridge detected and classified Compatible (ver={leg10?.BridgeVersion})");
                Assert(results, leg11 != null && leg11.Status == ModCompatStatus.Compatible && leg11.BridgeVersion.StartsWith("1.1"),
                    $"T14: Legacy v1.1 bridge detected and classified Compatible (ver={leg11?.BridgeVersion})");
                Assert(results, fut20 != null && fut20.Status == ModCompatStatus.IncompatibleUpdateSpoilCheck && fut20.RecommendedAction == ModCompatAction.UpdateSpoilCheck,
                    "T14: Future Major=2 bridge recommends UpdateSpoilCheck");
                Assert(results, obs0 != null && obs0.Status == ModCompatStatus.IncompatibleContactModAuthor && obs0.RecommendedAction == ModCompatAction.ContactModAuthor,
                    "T14: Obsolete Major=0 bridge recommends ContactModAuthor");

                // 2. ABI-major-independent endpoint + grouped notification + cross-session dismissal persistence
                ModCompatibilityManager.ResetDismissedWarnings(persistSettings: false);
                ModCompatibilityManager.RegisterSyntheticEntryForQA(fut20);
                ModCompatibilityManager.RegisterSyntheticEntryForQA(obs0);

                var unseen1 = ModCompatibilityManager.GetUnseenProblematicEntries();
                Assert(results, unseen1.Count == 2,
                    $"T14: Grouped unseen notification collects both incompatible mods together (got {unseen1.Count})");

                // Acknowledge -> same mod + version combination MUST be suppressed across sessions!
                ModCompatibilityManager.AcknowledgeWarnings(unseen1, persistSettings: false);
                var unseen2 = ModCompatibilityManager.GetUnseenProblematicEntries();
                Assert(results, unseen2.Count == 0 && settings.DismissedCompatWarningKeys.Contains(fut20.WarningKey),
                    "T14: Acknowledged warnings remembered by (mod + version pair) and suppressed");

                // Version bump on mod bridge -> produces NEW WarningKey -> surfaces again!
                var fut20Updated = new ModIntegrationCompatEntry
                {
                    ModPackageId = "qa.future.v20",
                    ModName = "Future V2.0 Mod",
                    BridgeVersion = "2.1.0",
                    ExpectedApiMajor = 2,
                    MinApiMinor = 1,
                    DetectedHostMajor = 1,
                    DetectedHostMinor = 2,
                    Status = ModCompatStatus.IncompatibleUpdateSpoilCheck,
                    ReasonCode = "HOST_TOO_OLD_MAJOR",
                    DetailMessage = "Mod bridge expects Spoil Check API v2.1+.",
                    DetectionSource = "handshake"
                };
                ModCompatibilityManager.RegisterSyntheticEntryForQA(fut20Updated);
                var unseen3 = ModCompatibilityManager.GetUnseenProblematicEntries();
                Assert(results, unseen3.Count == 1 && unseen3[0].ModPackageId == "qa.future.v20",
                    "T14: Version change produces a new WarningKey and notifies once again");

                // 3. Sanitized diagnostic report: contains all technical info & ZERO secret IDs or content!
                string report = ModCompatibilityManager.BuildSanitizedDiagnosticReport();
                bool hasTechInfo = report.Contains("Laurient.SpoilCheck") && report.Contains("qa.future.v20") && report.Contains("UpdateSpoilCheck") && report.Contains("ContactModAuthor");
                bool leaksAnySecret =
                    report.Contains("demo.alpha.glowing_cap") ||
                    report.Contains("demo.alpha.spore_burst") ||
                    report.Contains("demo.synergy.luminescent_rust") ||
                    report.Contains("Whispering Cap Spore") ||
                    report.Contains("bioluminescent");
                Assert(results, hasTechInfo && !leaksAnySecret,
                    "T14: Sanitized diagnostic report includes full technical info and ZERO secret IDs/content");
            }
            finally
            {
                ModCompatibilityManager.ClearSyntheticEntriesForQA();
                settings.DismissedCompatWarningKeys = savedDismissed;
            }

            LogSummary("V1.1-COMPAT-MANAGER", results);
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
#endif
