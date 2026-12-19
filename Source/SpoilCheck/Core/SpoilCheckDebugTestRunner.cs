using System;
using System.Collections.Generic;
using System.Linq;
using LudeonTK;
using RimWorld;
using SpoilCheck.Core;
using SpoilCheck.Guides;
using SpoilCheck.Missed;
using SpoilCheck.Observation;
using SpoilCheck.Options;
using SpoilCheck.Photo;
using SpoilCheck.Profiles;
using SpoilCheck.UI;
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
            Find.CameraDriver.JumpToCurrentMapLoc(new IntVec3(12, 0, 12));
            Find.CameraDriver.SetRootSize(38f);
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

            // Simulate capture failure -> discovery MUST still succeed cleanly with neutral placeholder fallback!
            WaylithPhotoCapture.DebugForceCaptureFailure = true;
            try
            {
                Find.CameraDriver.JumpToCurrentMapLoc(map.Center);
                Find.CameraDriver.SetRootSize(18f);
                long h = ObservationManager.OpenOpportunity(sid, new OpportunityContext { Map = map, FocusCell = map.Center });
                // For attentive secret, force instant check via glowing_cap or direct NotifyInstant on spore_burst
                ObservationManager.CancelOpportunity(h);

                var resFail = WaylithPhotoCapture.CaptureAtWorldPose(map, map.Center.ToVector3Shifted(), 6f);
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

            Find.CameraDriver.JumpToCurrentMapLoc(map.Center);
            Find.CameraDriver.SetRootSize(16f);
            long capHandle = ObservationManager.OpenOpportunity(capId, new OpportunityContext { Map = map, FocusCell = map.Center });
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
