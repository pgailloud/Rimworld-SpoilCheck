using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using LudeonTK;
using RimWorld;
using SpoilCheck.Core;
using SpoilCheck.Guides;
using SpoilCheck.Missed;
using SpoilCheck.Observation;
using SpoilCheck.Options;
using SpoilCheck.Photo;
using SpoilCheck.Polaroid;
using SpoilCheck.Profiles;
using SpoilCheck.UI;
using UnityEngine;
using Verse;

namespace SpoilCheck.Testing
{
    /// <summary>
    /// Fallback DebugActions for manual / non-companion control AND automated QA verification of
    /// Spoil Check's anti-spoiler testing modes, 5-second SPOILER ALERT, 30-discovery sequence,
    /// sandbox isolation, deferred anti-contamination, and recovery safety nets.
    /// </summary>
    public static class SpoilCheckTestingDebugActions
    {
        [DebugAction("SpoilCheck Testing", "Begin TechnicalTesting Session", allowedGameStates = AllowedGameStates.Entry | AllowedGameStates.Playing)]
        public static void DebugBeginTechnicalTesting()
        {
            var s = SpoilCheckTestSessionManager.BeginSession("DebugAction", SpoilCheckTestMode.TechnicalTesting);
            Log.Message($"[SpoilCheck.Testing] Mode={s.RequestedMode}, Phase={s.EffectivePhase}, Ready={s.Ready}");
        }

        [DebugAction("SpoilCheck Testing", "Switch to SecretTesting (5s SPOILER ALERT)", allowedGameStates = AllowedGameStates.Entry | AllowedGameStates.Playing)]
        public static void DebugSwitchSecretTesting()
        {
            var s = SpoilCheckTestSessionManager.SetMode(SpoilCheckTestMode.SecretTesting);
            Log.Message($"[SpoilCheck.Testing] Mode={s.RequestedMode}, Phase={s.EffectivePhase}, Ready={s.Ready}, AlertRemaining={s.AlertRemainingSeconds:0.0}s");
        }

        [DebugAction("SpoilCheck Testing", "End Test Session (Return to Normal)", allowedGameStates = AllowedGameStates.Entry | AllowedGameStates.Playing)]
        public static void DebugEndTestSession()
        {
            var s = SpoilCheckTestSessionManager.EndSession("debug_action_end");
            Log.Message($"[SpoilCheck.Testing] Mode={s.RequestedMode}, Phase={s.EffectivePhase}, SessionActive={s.SessionActive}");
        }

        [DebugAction("SpoilCheck Testing", "Log Test Session Status", allowedGameStates = AllowedGameStates.Entry | AllowedGameStates.Playing)]
        public static void DebugLogStatus()
        {
            var s = SpoilCheckTestSessionManager.GetStatus();
            Log.Message($"[SpoilCheck.Testing] Active={s.SessionActive}, Mode={s.RequestedMode}, Phase={s.EffectivePhase}, Ready={s.Ready}, AlertCount={s.AlertShownCountInSession}, Seq={s.SecretSequenceIndex}, Discoveries={s.DiscoveriesInCurrentSequence}, LeaseRem={s.LeaseRemainingSeconds:0.0}s, Reason={s.LastTransitionReason}");
        }

#if SPOILCHECK_QA
        /// <summary>
        /// Triggers 30 fictional secret discoveries in the active SecretTesting sandbox (for live GABS QA
        /// after the real 5.0-second SPOILER ALERT completes in paused gameplay).
        /// </summary>
        [DebugAction("SpoilCheck QA", "V1.2-Testing: Trigger 30 Fictional Discoveries (Active Mode)", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void Trigger30FictionalDiscoveriesForQA()
        {
            var map = Find.CurrentMap;
            IntVec3 cell = map.mapPawns.FreeColonistsSpawned.Count > 0
                ? map.mapPawns.FreeColonistsSpawned[0].Position
                : map.Center;
            if (map.fogGrid != null && map.fogGrid.IsFogged(cell))
                map.fogGrid.Unfog(cell);

            int validated = 0;
            for (int i = 0; i < 30; i++)
            {
                string sid = $"qa.testing.batch_{i:D2}";
                EnsureFictionalSecretRegistered(sid, $"Fictional Test Secret #{i + 1:D2}");
                if (ObservationManager.NotifyInstant(sid, new OpportunityContext { Map = map, FocusCell = cell }))
                    validated++;
            }

            var status = SpoilCheckTestSessionManager.GetStatus();
            Log.Message($"[SpoilCheck.QA] Trigger30FictionalDiscoveries: validated={validated}/30, phase={status.EffectivePhase}, alertShownCount={status.AlertShownCountInSession}, discoveriesInSeq={status.DiscoveriesInCurrentSequence}, isolated={status.IsolatedSandboxActive}");
        }

        /// <summary>
        /// Comprehensive deterministic QA suite verifying:
        /// - Normal mode preserved when GABS is connected without explicit session start
        /// - TechnicalTesting default suppresses discoveries, letters, Polaroids, guides, option unlocks & real profile writes
        /// - 5s SPOILER ALERT lock blocks discoveries & async wait completes cleanly on cancellation
        /// - 30 consecutive fictional discoveries trigger only 1 SPOILER ALERT in isolated sandbox
        /// - Deferred missed notifications & open test opportunities NEVER contaminate real profiles after EndSession
        /// - Re-arming alert on new distinct sequence (TechnicalTesting -> SecretTesting and End -> Begin)
        /// - Recovery on disconnect (3s grace), lease TTL expiration, crash orphan folder cleanup, and persisted test letter cleanup
        /// </summary>
        [DebugAction("SpoilCheck QA", "V1.2-Testing: Verify Anti-Spoiler Modes, Isolation, 30 Discoveries & Recovery", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void RunV12_AntiSpoilerTestingSuite()
        {
            var results = new List<string>();
            void Check(bool cond, string label) => results.Add((cond ? "[PASS] " : "[FAIL] ") + label);

            var map = Find.CurrentMap;
            IntVec3 cell = map.mapPawns.FreeColonistsSpawned.Count > 0
                ? map.mapPawns.FreeColonistsSpawned[0].Position
                : map.Center;
            if (map.fogGrid != null && map.fogGrid.IsFogged(cell))
                map.fogGrid.Unfog(cell);

            var realLocal = ProfileManager.RealLocalProfile;
            var realGlobal = ProfileManager.RealGlobalProfile;
            int realPhotosBefore = PhotoStorage.ComputeDiskStats().PhotoCount;
            bool prevPhotoCapture = SpoilCheckMod.Settings?.EnablePhotoCapture ?? true;

            // Ensure clean Normal start
            SpoilCheckTestSessionManager.EndSession("qa_pre_reset");
            var initStatus = SpoilCheckTestSessionManager.GetStatus();
            Check(!initStatus.SessionActive && initStatus.RequestedMode == SpoilCheckTestMode.Normal && initStatus.EffectivePhase == SpoilCheckTestPhase.Normal,
                "T15-1: Starts in Normal mode (GABS connection alone does NOT activate testing mode)");

            // Register fictional test secrets & option (never touches any real GeMiniMod)
            const string techSecId = "qa.testing.tech_blocked";
            const string techOptId = "qa.testing.tech_opt";
            const string deferredOppSecId = "qa.testing.deferred_opp";
            const string deferredMissSecId = "qa.testing.deferred_miss";
            EnsureFictionalSecretRegistered(techSecId, "Fictional Tech Probe");
            SecretRegistry.RegisterOption(new SecretOptionDefinition
            {
                OptionId = techOptId,
                ModPackageId = "qa.testing.mod",
                FallbackLabel = "Fictional Test Option",
                ValueType = typeof(bool),
                DefaultValue = false,
                RequiredSecretIds = new List<string> { techSecId }
            });
            SecretRegistry.RegisterSecret(new SecretDefinition
            {
                Id = deferredOppSecId,
                Category = SecretCategory.Discovery,
                OwnerModPackageId = "qa.testing.mod",
                FallbackTitle = "Fictional Deferred Opportunity",
                FallbackHint = "H",
                FallbackReveal = "R",
                ObservationFlags = ObservationFlags.UnfoggedZone | ObservationFlags.DirectObservation,
                CombineMode = ConditionCombineMode.AllOf,
                ObservationLevel = ObservationLevel.Close,
                AllowMissedOpportunityLetter = true
            });
            SecretRegistry.RegisterSecret(new SecretDefinition
            {
                Id = deferredMissSecId,
                Category = SecretCategory.Discovery,
                OwnerModPackageId = "qa.testing.mod",
                FallbackTitle = "Fictional Deferred Missed",
                FallbackHint = "H",
                FallbackReveal = "R",
                ObservationFlags = ObservationFlags.UnfoggedZone | ObservationFlags.DirectObservation,
                CombineMode = ConditionCombineMode.AllOf,
                ObservationLevel = ObservationLevel.Close,
                AllowMissedOpportunityLetter = true
            });

            // Clean any prior QA records on real profiles
            realLocal.RemoveRecordForQA(techSecId);
            realGlobal.RemoveRecordForQA(techSecId);
            for (int i = 0; i < 30; i++)
            {
                string sid = $"qa.testing.batch_{i:D2}";
                EnsureFictionalSecretRegistered(sid, $"Fictional Test Secret #{i + 1:D2}");
                realLocal.RemoveRecordForQA(sid);
                realGlobal.RemoveRecordForQA(sid);
            }

            float? origAlertDur = SpoilCheckTestSessionManager.AlertDurationSecondsOverride;
            float origGrace = SpoilCheckTestSessionManager.DisconnectGraceSecondsOverride;
            var origProvider = SpoilCheckTestSessionManager.DebugSessionCountProviderOverride;
            bool origUserAlertPref = SpoilCheckMod.Settings?.ShowAutomatedTestingSpoilerAlerts ?? true;
            int origUserAlertDur = SpoilCheckMod.Settings?.AutomatedTestingAlertDurationSeconds ?? 5;

            if (SpoilCheckMod.Settings != null)
            {
                SpoilCheckMod.Settings.ShowAutomatedTestingSpoilerAlerts = true;
                SpoilCheckMod.Settings.AutomatedTestingAlertDurationSeconds = 5;
            }

            try
            {
                // --- 2. TechnicalTesting (default on BeginSession) ---
                var sTech = SpoilCheckTestSessionManager.BeginSession("QA-Runner");
                Check(sTech.SessionActive && sTech.RequestedMode == SpoilCheckTestMode.TechnicalTesting &&
                      sTech.EffectivePhase == SpoilCheckTestPhase.TechnicalTesting && sTech.Ready && !sTech.IsolatedSandboxActive,
                    "T15-2: BeginSession defaults to TechnicalTesting (ready=true, sandbox off)");

                int lettersBeforeTech = Find.LetterStack.LettersListForReading.Count;
                bool instantInTech = ObservationManager.NotifyInstant(techSecId, new OpportunityContext { Map = map, FocusCell = cell });
                long oppInTech = ObservationManager.OpenOpportunity(deferredOppSecId, new OpportunityContext { Map = map, FocusCell = cell });
                bool spoilInTech = UniversalGuideService.MarkSpoiledVoluntarily(techSecId, realLocal);
                int revealedOptsInTech = SecretOptionsEngine.RevealOptionsAsSpoiled(new[] { techOptId }, realLocal);
                bool guideInTech = UniversalGuideService.TryConsumeGuideForHint(techSecId, out string guideErr);
                int lettersAfterTech = Find.LetterStack.LettersListForReading.Count;

                Check(!instantInTech && oppInTech == 0 && !spoilInTech && revealedOptsInTech == 0 && !guideInTech &&
                      guideErr == "SpoilCheck_Testing_BlockedError" &&
                      lettersAfterTech == lettersBeforeTech &&
                      !PolaroidOverlayController.IsPlaying &&
                      realLocal.GetDisplayState(techSecId) == SecretDisplayState.Hidden &&
                      !SecretOptionsEngine.IsOptionUnlocked(techOptId, realLocal),
                    "T15-3: TechnicalTesting suppresses discoveries, opportunities, letters, Polaroids, guides & option unlocks (real profile untouched)");

                // --- 3. SPOILER ALERT lock + clean cancellation of async wait ---
                SpoilCheckTestSessionManager.AlertDurationSecondsOverride = 5.0f;
                var sPending = SpoilCheckTestSessionManager.SetMode(SpoilCheckTestMode.SecretTesting);
                var waitTask = SpoilCheckTestSessionManager.WaitForSecretAlertAsync();
                bool blockedDuringAlert = ObservationManager.NotifyInstant(techSecId, new OpportunityContext { Map = map, FocusCell = cell });
                Check(sPending.EffectivePhase == SpoilCheckTestPhase.SecretTestingPendingAlert &&
                      sPending.AlertActive && !sPending.Ready && sPending.AlertRemainingSeconds > 4.0f &&
                      !blockedDuringAlert && !waitTask.IsCompleted,
                    "T15-4: Entering SecretTesting arms 5.0s SPOILER ALERT, sets ready=false, and blocks discoveries during countdown");

                // Cancel mid-countdown -> async waiter MUST finish cleanly without hanging or throwing
                SpoilCheckTestSessionManager.SetMode(SpoilCheckTestMode.TechnicalTesting, reason: "qa_cancel_alert");
                bool waitFinishedFast = waitTask.Wait(1000);
                var waitRes = waitFinishedFast ? waitTask.Result : null;
                Check(waitFinishedFast && waitRes != null && waitRes.Cancelled && !waitRes.Ready &&
                      waitRes.CancelledReason == "qa_cancel_alert",
                    $"T15-5: Async SPOILER ALERT waiter finishes cleanly on cancellation (completed={waitFinishedFast}, cancelled={waitRes?.Cancelled}, reason={waitRes?.CancelledReason})");

                // --- 4. SecretTesting active sequence: 30 consecutive discoveries with ONLY 1 alert ---
                // Use short override ONLY inside this synchronous debug action (real 5.0s paused wait is verified separately via live GABS tools!)
                SpoilCheckTestSessionManager.EndSession("qa_reset_for_30");
                SpoilCheckTestSessionManager.AlertDurationSecondsOverride = 0.05f;
                SpoilCheckTestSessionManager.BeginSession("QA-30", SpoilCheckTestMode.SecretTesting);
                var sw = System.Diagnostics.Stopwatch.StartNew();
                while (sw.Elapsed.TotalSeconds < 0.5 && !SpoilCheckTestSessionManager.GetStatus().Ready)
                {
                    Thread.Sleep(15);
                    SpoilCheckTestSessionManager.UpdateRealtime();
                }

                var sActive = SpoilCheckTestSessionManager.GetStatus();
                Check(sActive.EffectivePhase == SpoilCheckTestPhase.SecretTestingActive && sActive.Ready &&
                      sActive.IsolatedSandboxActive && sActive.AlertShownCountInSession == 1,
                    $"T15-6: SecretTesting becomes active after alert (phase={sActive.EffectivePhase}, alertCount={sActive.AlertShownCountInSession})");

                // Disable slow photo rendering for batch 2..29 while capturing real photo on #0 to test isolated temp photo folder cleanup!
                string tempPhotoFolder = SpoilCheckTestSessionManager.IsolatedPhotosFolder;
                int discovered30 = 0;
                for (int i = 0; i < 30; i++)
                {
                    if (SpoilCheckMod.Settings != null)
                        SpoilCheckMod.Settings.EnablePhotoCapture = (i == 0);
                    string sid = $"qa.testing.batch_{i:D2}";
                    if (ObservationManager.NotifyInstant(sid, new OpportunityContext { Map = map, FocusCell = cell }))
                        discovered30++;
                    if (i == 15)
                    {
                        // Redundant SetMode(SecretTesting) mid-sequence MUST NOT re-show alert
                        SpoilCheckTestSessionManager.SetMode(SpoilCheckTestMode.SecretTesting);
                    }
                }
                if (SpoilCheckMod.Settings != null)
                    SpoilCheckMod.Settings.EnablePhotoCapture = prevPhotoCapture;

                var sAfter30 = SpoilCheckTestSessionManager.GetStatus();
                bool tempPhotoCreated = !string.IsNullOrEmpty(tempPhotoFolder) && Directory.Exists(tempPhotoFolder) &&
                                        Directory.GetFiles(tempPhotoFolder, "*.png").Length > 0;
                Check(discovered30 == 30 && sAfter30.DiscoveriesInCurrentSequence == 30 &&
                      sAfter30.AlertShownCountInSession == 1 && tempPhotoCreated,
                    $"T15-7: 30 consecutive discoveries succeeded in isolated sandbox with strictly 1 SPOILER ALERT (disc={discovered30}/30, alerts={sAfter30.AlertShownCountInSession}, tempPhoto={tempPhotoCreated})");

                // Open a lingering test opportunity AND queue a deferred missed-opportunity letter in SecretTesting before closing!
                IntVec3 farCell = new IntVec3(Mathf.Clamp(cell.x + 80, 5, map.Size.x - 6), 0, Mathf.Clamp(cell.z + 80, 5, map.Size.z - 6));
                if (map.fogGrid != null && map.fogGrid.IsFogged(farCell))
                    map.fogGrid.Unfog(farCell);
                long lingeringTestHandle = ObservationManager.OpenOpportunity(deferredOppSecId, new OpportunityContext { Map = map, FocusCell = cell });
                long missTestHandle = ObservationManager.OpenOpportunity(deferredMissSecId, new OpportunityContext { Map = map, FocusCell = farCell });
                ObservationManager.CloseOpportunity(missTestHandle); // Queues deferred PendingMissed tagged with SecretTesting context

                // Verify re-arming alert on a new distinct sequence within the SAME session (SecretTesting -> Technical -> SecretTesting)
                SpoilCheckTestSessionManager.SetMode(SpoilCheckTestMode.TechnicalTesting);
                var sRearmed = SpoilCheckTestSessionManager.SetMode(SpoilCheckTestMode.SecretTesting);
                Check(sRearmed.EffectivePhase == SpoilCheckTestPhase.SecretTestingPendingAlert &&
                      sRearmed.AlertShownCountInSession == 2 && sRearmed.SecretSequenceIndex == 2,
                    $"T15-8: Leaving SecretTesting and entering a new distinct sequence rearms SPOILER ALERT (alerts={sRearmed.AlertShownCountInSession}, seq={sRearmed.SecretSequenceIndex})");

                // End session and verify 100% real-profile, letter, photo, and deferred anti-contamination isolation!
                SpoilCheckTestSessionManager.EndSession("qa_end_30");

                // Attempt to close lingering handle, step opportunities, and flush deferred missed notifications in Normal mode
                ObservationManager.CloseOpportunity(lingeringTestHandle);
                ObservationManager.StepActiveOpportunitiesForQA(1f);
                MissedOpportunityService.FlushNowForQA();

                int leakedRecordsLocal = 0;
                int leakedRecordsGlobal = 0;
                for (int i = 0; i < 30; i++)
                {
                    string sid = $"qa.testing.batch_{i:D2}";
                    if (realLocal.GetDisplayState(sid) != SecretDisplayState.Hidden) leakedRecordsLocal++;
                    if (realGlobal.GetDisplayState(sid) != SecretDisplayState.Hidden) leakedRecordsGlobal++;
                }
                int remainingTestLetters = Find.LetterStack.LettersListForReading.Count(l =>
                    (l is ChoiceLetter_SpoilCheckDiscovery d && d.IsFromTestSession) ||
                    (l is ChoiceLetter_SpoilCheckMissed m && m.IsFromTestSession));
                bool tempDirDeleted = string.IsNullOrEmpty(tempPhotoFolder) || !Directory.Exists(tempPhotoFolder);
                int realPhotosAfter = PhotoStorage.ComputeDiskStats().PhotoCount;

                Check(leakedRecordsLocal == 0 && leakedRecordsGlobal == 0 &&
                      remainingTestLetters == 0 && tempDirDeleted &&
                      realPhotosAfter == realPhotosBefore &&
                      !PolaroidOverlayController.IsPlaying,
                    $"T15-9: EndSession restored Normal cleanly with 0 leaks (local={leakedRecordsLocal}, global={leakedRecordsGlobal}, testLetters={remainingTestLetters}, tempDirDeleted={tempDirDeleted}, realPhotos={realPhotosBefore}->{realPhotosAfter})");

                // --- 5. Recovery safety nets: GABS disconnect (with grace), crash orphan photo dir, persisted test letter ---
                int simulatedClients = 1;
                SpoilCheckTestSessionManager.DebugSessionCountProviderOverride = () => simulatedClients;
                SpoilCheckTestSessionManager.DisconnectGraceSecondsOverride = 0.05f;
                SpoilCheckTestSessionManager.BeginSession("QA-Disconnect", SpoilCheckTestMode.TechnicalTesting);
                simulatedClients = 0;
                SpoilCheckTestSessionManager.UpdateRealtime(); // starts grace timer
                Thread.Sleep(70);
                SpoilCheckTestSessionManager.UpdateRealtime(); // exceeds grace -> auto EndSession("gabs_disconnected")
                var sAfterDisc = SpoilCheckTestSessionManager.GetStatus();
                Check(!sAfterDisc.SessionActive && sAfterDisc.EffectivePhase == SpoilCheckTestPhase.Normal &&
                      sAfterDisc.LastTransitionReason == "gabs_disconnected",
                    $"T15-10: GABS client disconnect triggers automatic fallback to Normal (reason={sAfterDisc.LastTransitionReason})");

                // Crash orphan folder cleanup
                string orphanDir = Path.Combine(ProfileManager.PhotosFolder, SpoilCheckTestSessionManager.TestPhotoDirPrefix + "crash_orphan_qa");
                Directory.CreateDirectory(orphanDir);
                File.WriteAllBytes(Path.Combine(orphanDir, "orphan.png"), new byte[] { 1, 2, 3, 4 });
                int cleanedOrphans = PhotoStorage.CleanupOrphanedTestFolders();
                Check(cleanedOrphans >= 1 && !Directory.Exists(orphanDir) && PhotoStorage.ComputeDiskStats().PhotoCount == realPhotosBefore,
                    $"T15-11: Crash recovery deletes orphaned _TestSession_* photo folders without touching real photos (cleaned={cleanedOrphans})");

                // Persisted test letter cleanup on game load in Normal mode
                var fakePersistedLetter = (ChoiceLetter_SpoilCheckDiscovery)LetterMaker.MakeLetter(
                    DefDatabase<LetterDef>.GetNamedSilentFail("SpoilCheck_DiscoveryLetter") ?? LetterDefOf.PositiveEvent);
                fakePersistedLetter.Label = "QA Test Letter";
                fakePersistedLetter.Text = "QA";
                fakePersistedLetter.SecretId = techSecId;
                fakePersistedLetter.IsFromTestSession = true;
                Find.LetterStack.ReceiveLetter(fakePersistedLetter);
                SpoilCheckTestSessionManager.OnGameLoadedOrStarted();
                bool persistedPurged = !Find.LetterStack.LettersListForReading.Contains(fakePersistedLetter);
                Check(persistedPurged,
                    "T15-12: Persisted test-session letters are automatically purged on load in Normal mode");

                // Inactivity lease TTL expiration recovery
                SpoilCheckTestSessionManager.DebugSessionCountProviderOverride = () => 1; // GABS still connected
                SpoilCheckTestSessionManager.DebugLeaseOverrideSeconds = 0.05f;
                SpoilCheckTestSessionManager.BeginSession("QA-TTL", SpoilCheckTestMode.TechnicalTesting, leaseSeconds: 30f);
                Thread.Sleep(70);
                SpoilCheckTestSessionManager.UpdateRealtime();
                var sAfterTtl = SpoilCheckTestSessionManager.GetStatus();
                Check(!sAfterTtl.SessionActive && sAfterTtl.EffectivePhase == SpoilCheckTestPhase.Normal &&
                      sAfterTtl.LastTransitionReason == "lease_expired",
                    $"T15-13: Inactivity lease TTL expiration restores Normal even if GABS stays connected (reason={sAfterTtl.LastTransitionReason})");

                // --- 6. User preferences (5s / 10s / disabled) & GABS showSpoilerAlert override ---
                SpoilCheckTestSessionManager.DebugLeaseOverrideSeconds = null;
                SpoilCheckTestSessionManager.DebugSessionCountProviderOverride = origProvider;
                SpoilCheckTestSessionManager.AlertDurationSecondsOverride = null; // Use real user settings!

                // T15-14: Configured 10s user setting honored when showSpoilerAlert is omitted
                if (SpoilCheckMod.Settings != null)
                {
                    SpoilCheckMod.Settings.ShowAutomatedTestingSpoilerAlerts = true;
                    SpoilCheckMod.Settings.AutomatedTestingAlertDurationSeconds = 10;
                }
                var s10 = SpoilCheckTestSessionManager.BeginSession("QA-10s", SpoilCheckTestMode.SecretTesting);
                Check(s10.EffectivePhase == SpoilCheckTestPhase.SecretTestingPendingAlert && !s10.Ready &&
                      Mathf.Abs(s10.AlertDurationSeconds - 10f) < 0.01f && s10.AlertRemainingSeconds > 9.0f &&
                      s10.ConfiguredAlertDurationSeconds == 10,
                    $"T15-14: User setting 10s arms 10.0s SPOILER ALERT when showSpoilerAlert is omitted (dur={s10.AlertDurationSeconds:0.0}s, rem={s10.AlertRemainingSeconds:0.0}s)");
                SpoilCheckTestSessionManager.EndSession("qa_10s_done");

                // T15-15: User preference disabled + showSpoilerAlert omitted -> immediate SecretTestingActive with FULL isolation
                if (SpoilCheckMod.Settings != null)
                {
                    SpoilCheckMod.Settings.ShowAutomatedTestingSpoilerAlerts = false;
                    SpoilCheckMod.Settings.AutomatedTestingAlertDurationSeconds = 10;
                }
                var sPrefOff = SpoilCheckTestSessionManager.BeginSession("QA-PrefOff", SpoilCheckTestMode.SecretTesting);
                bool discPrefOff = ObservationManager.NotifyInstant("qa.testing.batch_00", new OpportunityContext { Map = map, FocusCell = cell });
                SpoilCheckTestSessionManager.EndSession("qa_pref_off_done");
                Check(sPrefOff.EffectivePhase == SpoilCheckTestPhase.SecretTestingActive && sPrefOff.Ready &&
                      !sPrefOff.AlertActive && sPrefOff.AlertShownCountInSession == 0 && sPrefOff.AlertSkippedForCurrentSequence &&
                      sPrefOff.IsolatedSandboxActive && discPrefOff &&
                      realLocal.GetDisplayState("qa.testing.batch_00") == SecretDisplayState.Hidden,
                    "T15-15: User preference disabled + omitted showSpoilerAlert starts SecretTesting immediately with full sandbox isolation");

                // T15-16: Explicit showSpoilerAlert=true overrides disabled user preference and uses configured duration (10s)
                var sForceOn = SpoilCheckTestSessionManager.BeginSession("QA-ForceOn", SpoilCheckTestMode.SecretTesting, showSpoilerAlert: true);
                Check(sForceOn.EffectivePhase == SpoilCheckTestPhase.SecretTestingPendingAlert && !sForceOn.Ready &&
                      sForceOn.AlertActive && sForceOn.AlertShownCountInSession == 1 && !sForceOn.AlertSkippedForCurrentSequence &&
                      Mathf.Abs(sForceOn.AlertDurationSeconds - 10f) < 0.01f,
                    $"T15-16: Explicit showSpoilerAlert=true overrides disabled user preference for configured duration ({sForceOn.AlertDurationSeconds:0.0}s)");
                SpoilCheckTestSessionManager.EndSession("qa_force_on_done");

                // T15-17: Explicit showSpoilerAlert=false overrides enabled user preference -> immediate SecretTestingActive + full isolation
                if (SpoilCheckMod.Settings != null)
                {
                    SpoilCheckMod.Settings.ShowAutomatedTestingSpoilerAlerts = true;
                    SpoilCheckMod.Settings.AutomatedTestingAlertDurationSeconds = 5;
                }
                var sForceOff = SpoilCheckTestSessionManager.BeginSession("QA-ForceOff", SpoilCheckTestMode.SecretTesting, showSpoilerAlert: false);
                bool discForceOff = ObservationManager.NotifyInstant("qa.testing.batch_01", new OpportunityContext { Map = map, FocusCell = cell });
                // Calling SetMode(SecretTesting, showSpoilerAlert: true) mid-sequence MUST NOT repeat alert in same continuous sequence
                var sMidSeq = SpoilCheckTestSessionManager.SetMode(SpoilCheckTestMode.SecretTesting, showSpoilerAlert: true);
                SpoilCheckTestSessionManager.EndSession("qa_force_off_done");
                Check(sForceOff.EffectivePhase == SpoilCheckTestPhase.SecretTestingActive && sForceOff.Ready &&
                      !sForceOff.AlertActive && sForceOff.AlertShownCountInSession == 0 && sForceOff.IsolatedSandboxActive &&
                      discForceOff && sMidSeq.EffectivePhase == SpoilCheckTestPhase.SecretTestingActive &&
                      sMidSeq.AlertShownCountInSession == 0 &&
                      realLocal.GetDisplayState("qa.testing.batch_01") == SecretDisplayState.Hidden,
                    "T15-17: Explicit showSpoilerAlert=false starts immediately with full sandbox isolation & no mid-sequence alert");
            }
            finally
            {
                if (SpoilCheckMod.Settings != null)
                {
                    SpoilCheckMod.Settings.EnablePhotoCapture = prevPhotoCapture;
                    SpoilCheckMod.Settings.ShowAutomatedTestingSpoilerAlerts = origUserAlertPref;
                    SpoilCheckMod.Settings.AutomatedTestingAlertDurationSeconds = origUserAlertDur;
                }
                SpoilCheckTestSessionManager.AlertDurationSecondsOverride = origAlertDur;
                SpoilCheckTestSessionManager.DisconnectGraceSecondsOverride = origGrace;
                SpoilCheckTestSessionManager.DebugSessionCountProviderOverride = origProvider;
                SpoilCheckTestSessionManager.DebugLeaseOverrideSeconds = null;
                SpoilCheckTestSessionManager.EndSession("qa_finally_cleanup");
            }

            int fails = results.Count(r => r.StartsWith("[FAIL]"));
            string header = $"[SpoilCheck.QA] === V1.2-ANTI-SPOILER-TESTING RESULT: {(fails == 0 ? "ALL PASS" : fails + " FAIL(S)")} ({results.Count - fails}/{results.Count}) ===";
            if (fails == 0) Log.Message(header + "\n" + string.Join("\n", results));
            else Log.Error(header + "\n" + string.Join("\n", results));
        }

        private static void EnsureFictionalSecretRegistered(string secretId, string title)
        {
            if (SecretRegistry.TryGetSecret(secretId) != null)
                return;
            SecretRegistry.RegisterSecret(new SecretDefinition
            {
                Id = secretId,
                Category = SecretCategory.Discovery,
                OwnerModPackageId = "qa.testing.mod",
                OwnerModName = "Spoil Check QA Fictional Mod",
                FallbackTitle = title,
                FallbackHint = "Fictional hint for automated testing.",
                FallbackReveal = "Fictional reveal for automated testing.",
                ObservationFlags = ObservationFlags.Systematic,
                CombineMode = ConditionCombineMode.AllOf,
                ObservationLevel = ObservationLevel.Normal,
                AllowMissedOpportunityLetter = false
            });
        }
#endif
    }
}
