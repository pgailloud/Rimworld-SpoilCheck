using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using RimWorld;
using SpoilCheck.Core;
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
    /// Runtime-only anti-spoiler test session coordinator for GABS / AI agents.
    ///
    /// Design invariants:
    /// - Strictly in-memory: never serialized into ModSettings, GlobalProfile.xml, or .rws saves.
    /// - Never auto-enabled simply because GABS or RimBridgeServer is installed or connected.
    /// - Explicit automated sessions default to TechnicalTesting (all discovery recording & UI suppressed).
    /// - Entering SecretTesting always enforces a 5.0-second real-time SPOILER ALERT (even while paused)
    ///   with a dual lock (engine suppression + async GABS wait) before the first revealing test can run.
    /// - The SPOILER ALERT is shown ONCE per continuous SecretTesting sequence (e.g., 30 consecutive
    ///   discoveries trigger only 1 alert), and rearms automatically upon leaving SecretTesting.
    /// - Triple recovery safety net: non-persistent state + optional GabpServer disconnect watch (3s grace)
    ///   + configurable inactivity lease TTL (default 15 min) + clickable in-game Return-to-Normal banner.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class SpoilCheckTestSessionManager
    {
        public const float DefaultAlertDurationSeconds = 5.0f;
        public const float DefaultLeaseSeconds = 900f;
        public const float MinLeaseSeconds = 30f;
        public const float MaxLeaseSeconds = 7200f;
        public const float DisconnectGraceSeconds = 3.0f;
        public const string TestPhotoDirPrefix = "_TestSession_";

        private static readonly object sync = new object();

        // Runtime-only session state (NEVER saved to disk)
        private static bool sessionActive;
        private static string currentSessionId;
        private static string agentName;
        private static SpoilCheckTestMode requestedMode = SpoilCheckTestMode.Normal;
        private static SpoilCheckTestPhase effectivePhase = SpoilCheckTestPhase.Normal;
        private static int alertShownCountInSession;
        private static int secretSequenceIndex;
        private static int discoveriesInCurrentSequence;
        private static bool secretSequenceAlertCompleted;
        private static bool alertSkippedForCurrentSequence;
        private static float currentAlertDurationSeconds = DefaultAlertDurationSeconds;
        private static string lastTransitionReason = "startup";

        // Real-time clocks (independent of RimWorld pause & game speed)
        private static readonly Stopwatch alertStopwatch = new Stopwatch();
        private static readonly Stopwatch leaseStopwatch = new Stopwatch();
        private static readonly Stopwatch disconnectGraceStopwatch = new Stopwatch();
        private static float leaseDurationSeconds = DefaultLeaseSeconds;
        private static bool gabsConnectedAtSessionStart;

        // Async completion waiter for the 5.0s SPOILER ALERT
        private static TaskCompletionSource<SecretAlertWaitResult> pendingAlertTcs;

        // Isolated SecretTesting sandbox
        private static SecretProfile isolatedLocalProfile;
        private static SecretProfile isolatedGlobalProfile;
        private static string isolatedPhotosFolder;
        private static readonly HashSet<Letter> trackedTestLetters = new HashSet<Letter>();

        // Optional reflection cache for passive RimBridgeServer / GabpServer connection observation (zero hard dependency)
        private static bool gabpReflectionProbed;
        private static FieldInfo rimBridgeServerField;
        private static PropertyInfo gabpSessionCountProp;

        // QA-only deterministic hooks (null = use user's SpoilCheckSettings preferences)
        internal static float? AlertDurationSecondsOverride = null;
        internal static Func<int?> DebugSessionCountProviderOverride = null;
        internal static float DisconnectGraceSecondsOverride = DisconnectGraceSeconds;
        internal static float? DebugLeaseOverrideSeconds = null;

        public static int GetConfiguredAlertDurationSettingSeconds()
        {
            int raw = SpoilCheckMod.Settings?.AutomatedTestingAlertDurationSeconds ?? 5;
            return raw >= 10 ? 10 : 5;
        }

        public static bool GetUserSpoilerAlertPreferenceEnabled()
        {
            return SpoilCheckMod.Settings?.ShowAutomatedTestingSpoilerAlerts ?? true;
        }

        private static float ResolveEffectiveAlertDurationSecondsLocked()
        {
            if (AlertDurationSecondsOverride.HasValue)
                return Mathf.Max(0.01f, AlertDurationSecondsOverride.Value);
            return GetConfiguredAlertDurationSettingSeconds();
        }

        private static bool ResolveShouldShowAlertLocked(bool? showSpoilerAlertOverride)
        {
            if (showSpoilerAlertOverride.HasValue)
                return showSpoilerAlertOverride.Value;
            return GetUserSpoilerAlertPreferenceEnabled();
        }

        static SpoilCheckTestSessionManager()
        {
            // Crash recovery: remove any orphaned _TestSession_* photo folders left behind by an unclean exit
            PhotoStorage.CleanupOrphanedTestFolders();
        }

        public static bool IsSessionActive
        {
            get { lock (sync) return sessionActive; }
        }

        public static SpoilCheckTestMode RequestedMode
        {
            get { lock (sync) return requestedMode; }
        }

        public static SpoilCheckTestPhase EffectivePhase
        {
            get { lock (sync) return effectivePhase; }
        }

        /// <summary>
        /// True when all discovery recording, letters, Polaroids, option unlocks, progression updates,
        /// and secret DevMode logs MUST be suppressed (TechnicalTesting or during the 5s SPOILER ALERT countdown).
        /// </summary>
        public static bool IsDiscoverySuppressed
        {
            get
            {
                lock (sync)
                {
                    return effectivePhase == SpoilCheckTestPhase.TechnicalTesting ||
                           effectivePhase == SpoilCheckTestPhase.SecretTestingPendingAlert;
                }
            }
        }

        public static bool IsSecretTestingAlertPending
        {
            get { lock (sync) return effectivePhase == SpoilCheckTestPhase.SecretTestingPendingAlert; }
        }

        public static bool IsIsolatedSandboxActive
        {
            get { lock (sync) return effectivePhase == SpoilCheckTestPhase.SecretTestingActive; }
        }

        public static SecretProfile IsolatedLocalProfile
        {
            get { lock (sync) return effectivePhase == SpoilCheckTestPhase.SecretTestingActive ? isolatedLocalProfile : null; }
        }

        public static SecretProfile IsolatedGlobalProfile
        {
            get { lock (sync) return effectivePhase == SpoilCheckTestPhase.SecretTestingActive ? isolatedGlobalProfile : null; }
        }

        public static string IsolatedPhotosFolder
        {
            get { lock (sync) return effectivePhase == SpoilCheckTestPhase.SecretTestingActive ? isolatedPhotosFolder : null; }
        }

        /// <summary>
        /// Context token attached to opportunities, deferred missed-opportunity batches, and Polaroids.
        /// Null in Normal mode; unique "sessionId:sequenceIndex" in SecretTestingActive.
        /// Guarantees that deferred test events can NEVER contaminate real profiles after session closure.
        /// </summary>
        public static string CurrentContextToken
        {
            get
            {
                lock (sync)
                {
                    if (effectivePhase == SpoilCheckTestPhase.SecretTestingActive && !string.IsNullOrEmpty(currentSessionId))
                        return $"{currentSessionId}:{secretSequenceIndex}";
                    return null;
                }
            }
        }

        public static bool MatchesCurrentContext(string contextToken)
        {
            lock (sync)
            {
                if (effectivePhase == SpoilCheckTestPhase.Normal)
                    return string.IsNullOrEmpty(contextToken);

                if (effectivePhase == SpoilCheckTestPhase.SecretTestingActive)
                {
                    string expected = $"{currentSessionId}:{secretSequenceIndex}";
                    return string.Equals(contextToken, expected, StringComparison.Ordinal);
                }

                // TechnicalTesting or SecretTestingPendingAlert: never allow any discovery/deferred delivery
                return false;
            }
        }

        public static bool IsIsolatedProfile(SecretProfile profile)
        {
            if (profile == null)
                return false;
            lock (sync)
            {
                return ReferenceEquals(profile, isolatedLocalProfile) || ReferenceEquals(profile, isolatedGlobalProfile);
            }
        }

        public static TestSessionStatusSnapshot BeginSession(
            string callerAgentName = null,
            SpoilCheckTestMode initialMode = SpoilCheckTestMode.TechnicalTesting,
            float leaseSeconds = DefaultLeaseSeconds,
            bool resetIsolatedProfiles = true,
            bool? showSpoilerAlert = null)
        {
            if (initialMode == SpoilCheckTestMode.Normal)
                return EndSession("begin_with_normal");

            bool cleanupNeeded = false;
            bool enteredSecretImmediately = false;
            string oldPhotosFolder = null;
            List<Letter> lettersToPurge = null;
            TaskCompletionSource<SecretAlertWaitResult> cancelledTcs = null;

            lock (sync)
            {
                // If an earlier session was already open, tear down its sandbox & cancel any pending alert cleanly
                if (sessionActive)
                {
                    cleanupNeeded = true;
                    oldPhotosFolder = isolatedPhotosFolder;
                    lettersToPurge = DetachTrackedLettersLocked();
                    cancelledTcs = DetachPendingAlertTcsLocked();
                    isolatedLocalProfile = null;
                    isolatedGlobalProfile = null;
                    isolatedPhotosFolder = null;
                }

                sessionActive = true;
                currentSessionId = Guid.NewGuid().ToString("N").Substring(0, 12);
                agentName = string.IsNullOrWhiteSpace(callerAgentName) ? "AutomatedAgent" : callerAgentName.Trim();
                alertShownCountInSession = 0;
                secretSequenceIndex = 0;
                discoveriesInCurrentSequence = 0;
                secretSequenceAlertCompleted = false;
                alertSkippedForCurrentSequence = false;
                currentAlertDurationSeconds = ResolveEffectiveAlertDurationSecondsLocked();
                leaseDurationSeconds = Mathf.Clamp(leaseSeconds, MinLeaseSeconds, MaxLeaseSeconds);
                leaseStopwatch.Restart();
                disconnectGraceStopwatch.Reset();

                int? liveClients = TryReadGabpSessionCount();
                gabsConnectedAtSessionStart = liveClients.HasValue && liveClients.Value > 0;

                if (initialMode == SpoilCheckTestMode.SecretTesting)
                {
                    bool shouldShowAlert = ResolveShouldShowAlertLocked(showSpoilerAlert);
                    if (shouldShowAlert)
                    {
                        StartSecretTestingAlertLocked(resetIsolatedProfiles: true, reason: "session_started_secret_testing");
                    }
                    else
                    {
                        StartSecretTestingImmediatelyLocked(
                            reason: showSpoilerAlert.HasValue
                                ? "session_started_secret_testing_alert_disabled_by_caller"
                                : "session_started_secret_testing_alert_disabled_by_settings");
                        enteredSecretImmediately = true;
                    }
                }
                else
                {
                    requestedMode = SpoilCheckTestMode.TechnicalTesting;
                    effectivePhase = SpoilCheckTestPhase.TechnicalTesting;
                    alertStopwatch.Reset();
                    lastTransitionReason = "session_started_technical_testing";
                }
            }

            if (cancelledTcs != null)
                CompleteAlertTcsCancelled(cancelledTcs, "superseded_by_new_session");

            if (cleanupNeeded)
                PerformSandboxCleanupOnMainThread(oldPhotosFolder, lettersToPurge);

            if (enteredSecretImmediately)
            {
                ProfileManager.ResetViewedProfileToActive();
                SecretOptionsEngine.NotifyEffectiveOptionsChanged();
            }

            // Entering TechnicalTesting or PendingAlert immediately silences any active Polaroids/pending missed
            if (IsDiscoverySuppressed)
            {
                PolaroidOverlayController.ResetRuntimeState();
                MissedOpportunityService.ClearTestSessionPending();
                WaylithPhotoCapture.CloseManualViewfinder();
            }

            Log.Message($"[SpoilCheck.Testing] Session '{currentSessionId}' started (agent='{agentName}', requested={requestedMode}, phase={effectivePhase}, lease={leaseDurationSeconds:0}s).");
            return GetStatus();
        }

        public static TestSessionStatusSnapshot SetMode(
            SpoilCheckTestMode mode,
            bool resetIsolatedProfiles = false,
            string reason = null,
            bool? showSpoilerAlert = null)
        {
            if (mode == SpoilCheckTestMode.Normal)
                return EndSession(string.IsNullOrEmpty(reason) ? "set_mode_normal" : reason);

            bool leavingSecretSandbox = false;
            bool enteredSecretImmediately = false;
            string oldPhotosFolder = null;
            List<Letter> lettersToPurge = null;
            TaskCompletionSource<SecretAlertWaitResult> cancelledTcs = null;
            TaskCompletionSource<SecretAlertWaitResult> completedTcs = null;
            bool shouldResetIsolated = false;

            lock (sync)
            {
                // Auto-start a session if SetMode(TechnicalTesting/SecretTesting) was called directly
                if (!sessionActive)
                {
                    sessionActive = true;
                    currentSessionId = Guid.NewGuid().ToString("N").Substring(0, 12);
                    agentName = "AutomatedAgent";
                    alertShownCountInSession = 0;
                    secretSequenceIndex = 0;
                    discoveriesInCurrentSequence = 0;
                    secretSequenceAlertCompleted = false;
                    alertSkippedForCurrentSequence = false;
                    currentAlertDurationSeconds = ResolveEffectiveAlertDurationSecondsLocked();
                    leaseDurationSeconds = DefaultLeaseSeconds;
                    int? liveClients = TryReadGabpSessionCount();
                    gabsConnectedAtSessionStart = liveClients.HasValue && liveClients.Value > 0;
                }

                // Refresh inactivity lease on every explicit mode transition
                leaseStopwatch.Restart();
                disconnectGraceStopwatch.Reset();

                if (mode == SpoilCheckTestMode.TechnicalTesting)
                {
                    if (effectivePhase == SpoilCheckTestPhase.SecretTestingActive ||
                        effectivePhase == SpoilCheckTestPhase.SecretTestingPendingAlert)
                    {
                        leavingSecretSandbox = true;
                        oldPhotosFolder = isolatedPhotosFolder;
                        lettersToPurge = DetachTrackedLettersLocked();
                        cancelledTcs = DetachPendingAlertTcsLocked();
                        isolatedLocalProfile = null;
                        isolatedGlobalProfile = null;
                        isolatedPhotosFolder = null;
                    }

                    // Leaving SecretTesting ALWAYS rearms the SPOILER ALERT for any future distinct sequence
                    secretSequenceAlertCompleted = false;
                    alertSkippedForCurrentSequence = false;
                    discoveriesInCurrentSequence = 0;
                    alertStopwatch.Reset();
                    requestedMode = SpoilCheckTestMode.TechnicalTesting;
                    effectivePhase = SpoilCheckTestPhase.TechnicalTesting;
                    lastTransitionReason = string.IsNullOrEmpty(reason) ? "switched_to_technical_testing" : reason;
                }
                else if (mode == SpoilCheckTestMode.SecretTesting)
                {
                    // Continuous sequence check: if ALREADY in SecretTestingActive, DO NOT show the alert again!
                    if (effectivePhase == SpoilCheckTestPhase.SecretTestingActive && secretSequenceAlertCompleted)
                    {
                        if (resetIsolatedProfiles)
                        {
                            leavingSecretSandbox = true;
                            oldPhotosFolder = isolatedPhotosFolder;
                            lettersToPurge = DetachTrackedLettersLocked();
                            shouldResetIsolated = true;
                        }
                        lastTransitionReason = string.IsNullOrEmpty(reason) ? "continued_secret_testing" : reason;
                    }
                    else if (effectivePhase == SpoilCheckTestPhase.SecretTestingPendingAlert)
                    {
                        if (showSpoilerAlert.HasValue && !showSpoilerAlert.Value)
                        {
                            // Explicit override showSpoilerAlert=false during countdown -> start immediately with full sandbox!
                            alertStopwatch.Stop();
                            InitializeIsolatedSandboxLocked();
                            effectivePhase = SpoilCheckTestPhase.SecretTestingActive;
                            secretSequenceAlertCompleted = true;
                            alertSkippedForCurrentSequence = true;
                            lastTransitionReason = string.IsNullOrEmpty(reason) ? "secret_alert_skipped_by_caller" : reason;
                            completedTcs = DetachPendingAlertTcsLocked();
                            enteredSecretImmediately = true;
                        }
                        else
                        {
                            // Already counting down the alert for this sequence; do not restart or duplicate it
                            lastTransitionReason = string.IsNullOrEmpty(reason) ? "secret_testing_alert_in_progress" : reason;
                        }
                    }
                    else
                    {
                        // Entering a NEW distinct SecretTesting sequence: honor showSpoilerAlert override or user preference
                        bool shouldShowAlert = ResolveShouldShowAlertLocked(showSpoilerAlert);
                        if (shouldShowAlert)
                        {
                            StartSecretTestingAlertLocked(
                                resetIsolatedProfiles: true,
                                reason: string.IsNullOrEmpty(reason) ? "entered_secret_testing_sequence" : reason);
                        }
                        else
                        {
                            StartSecretTestingImmediatelyLocked(
                                reason: !string.IsNullOrEmpty(reason)
                                    ? reason
                                    : (showSpoilerAlert.HasValue
                                        ? "secret_testing_immediate_alert_disabled_by_caller"
                                        : "secret_testing_immediate_alert_disabled_by_settings"));
                            enteredSecretImmediately = true;
                        }
                    }
                }
            }

            if (cancelledTcs != null)
                CompleteAlertTcsCancelled(cancelledTcs, string.IsNullOrEmpty(reason) ? "mode_changed_to_technical_testing" : reason);

            if (leavingSecretSandbox)
            {
                PerformSandboxCleanupOnMainThread(oldPhotosFolder, lettersToPurge);
                if (shouldResetIsolated)
                {
                    lock (sync)
                    {
                        if (effectivePhase == SpoilCheckTestPhase.SecretTestingActive)
                        {
                            InitializeIsolatedSandboxLocked();
                            discoveriesInCurrentSequence = 0;
                        }
                    }
                    ProfileManager.ResetViewedProfileToActive();
                    SecretOptionsEngine.NotifyEffectiveOptionsChanged();
                }
            }

            if (enteredSecretImmediately)
            {
                ProfileManager.ResetViewedProfileToActive();
                SecretOptionsEngine.NotifyEffectiveOptionsChanged();
            }

            if (completedTcs != null)
            {
                completedTcs.TrySetResult(new SecretAlertWaitResult
                {
                    Ready = true,
                    CompletedNormally = true,
                    Cancelled = false,
                    Status = GetStatus()
                });
            }

            if (IsDiscoverySuppressed)
            {
                PolaroidOverlayController.ResetRuntimeState();
                MissedOpportunityService.ClearTestSessionPending();
                WaylithPhotoCapture.CloseManualViewfinder();
            }

            return GetStatus();
        }

        public static TestSessionStatusSnapshot Heartbeat(float? extendLeaseSeconds = null)
        {
            lock (sync)
            {
                if (sessionActive)
                {
                    if (extendLeaseSeconds.HasValue)
                        leaseDurationSeconds = Mathf.Clamp(extendLeaseSeconds.Value, MinLeaseSeconds, MaxLeaseSeconds);
                    leaseStopwatch.Restart();
                    disconnectGraceStopwatch.Reset();
                }
            }
            return GetStatus();
        }

        public static TestSessionStatusSnapshot EndSession(string reason = "explicit_end")
        {
            bool wasActive;
            string endedId;
            string oldPhotosFolder;
            List<Letter> lettersToPurge;
            TaskCompletionSource<SecretAlertWaitResult> cancelledTcs;

            lock (sync)
            {
                wasActive = sessionActive;
                endedId = currentSessionId;
                oldPhotosFolder = isolatedPhotosFolder;
                lettersToPurge = DetachTrackedLettersLocked();
                cancelledTcs = DetachPendingAlertTcsLocked();

                sessionActive = false;
                currentSessionId = null;
                agentName = null;
                requestedMode = SpoilCheckTestMode.Normal;
                effectivePhase = SpoilCheckTestPhase.Normal;
                secretSequenceAlertCompleted = false;
                alertSkippedForCurrentSequence = false;
                discoveriesInCurrentSequence = 0;
                alertStopwatch.Reset();
                leaseStopwatch.Reset();
                disconnectGraceStopwatch.Reset();
                gabsConnectedAtSessionStart = false;
                isolatedLocalProfile = null;
                isolatedGlobalProfile = null;
                isolatedPhotosFolder = null;
                lastTransitionReason = string.IsNullOrEmpty(reason) ? "explicit_end" : reason;
            }

            if (cancelledTcs != null)
                CompleteAlertTcsCancelled(cancelledTcs, lastTransitionReason);

            if (wasActive || !string.IsNullOrEmpty(oldPhotosFolder) || (lettersToPurge != null && lettersToPurge.Count > 0))
            {
                PerformSandboxCleanupOnMainThread(oldPhotosFolder, lettersToPurge);
                Log.Message($"[SpoilCheck.Testing] Session '{endedId ?? "none"}' ended (reason='{lastTransitionReason}'); restored Normal mode and real profiles.");
            }

            return GetStatus();
        }

        /// <summary>
        /// Asynchronously awaits the completion of the mandatory 5.0-second SPOILER ALERT.
        /// Always completes cleanly (never hangs) when the alert finishes OR if the alert/session is cancelled.
        /// </summary>
        public static async Task<SecretAlertWaitResult> WaitForSecretAlertAsync(CancellationToken cancellationToken = default)
        {
            Task<SecretAlertWaitResult> waitTask;
            lock (sync)
            {
                if (effectivePhase == SpoilCheckTestPhase.SecretTestingActive)
                {
                    return new SecretAlertWaitResult
                    {
                        Ready = true,
                        CompletedNormally = true,
                        Cancelled = false,
                        Status = BuildStatusLocked()
                    };
                }

                if (effectivePhase != SpoilCheckTestPhase.SecretTestingPendingAlert || pendingAlertTcs == null)
                {
                    return new SecretAlertWaitResult
                    {
                        Ready = false,
                        CompletedNormally = false,
                        Cancelled = true,
                        CancelledReason = "not_in_secret_testing_alert",
                        Status = BuildStatusLocked()
                    };
                }

                waitTask = pendingAlertTcs.Task;
            }

            if (!cancellationToken.CanBeCanceled)
                return await waitTask.ConfigureAwait(false);

            var callerCancelTcs = new TaskCompletionSource<SecretAlertWaitResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            using (cancellationToken.Register(() =>
            {
                callerCancelTcs.TrySetResult(new SecretAlertWaitResult
                {
                    Ready = false,
                    CompletedNormally = false,
                    Cancelled = true,
                    CancelledReason = "caller_cancelled",
                    Status = GetStatus()
                });
            }))
            {
                var finished = await Task.WhenAny(waitTask, callerCancelTcs.Task).ConfigureAwait(false);
                return await finished.ConfigureAwait(false);
            }
        }

        /// <summary>
        /// Driven every real-time UI frame (both UIRoot_Play and UIRoot_Entry, including while paused).
        /// Advances the 5.0s SPOILER ALERT countdown, enforces inactivity TTL, and monitors GABS disconnect.
        /// </summary>
        public static void UpdateRealtime()
        {
            TaskCompletionSource<SecretAlertWaitResult> completedAlertTcs = null;
            bool enteredSecretActive = false;
            string autoEndReason = null;

            lock (sync)
            {
                if (!sessionActive)
                    return;

                // 1. Check real-time SPOILER ALERT completion (5s or 10s configured; runs even when RimWorld is paused!)
                if (effectivePhase == SpoilCheckTestPhase.SecretTestingPendingAlert)
                {
                    float duration = Mathf.Max(0.01f, currentAlertDurationSeconds);
                    if (alertStopwatch.Elapsed.TotalSeconds >= duration)
                    {
                        alertStopwatch.Stop();
                        InitializeIsolatedSandboxLocked();
                        effectivePhase = SpoilCheckTestPhase.SecretTestingActive;
                        secretSequenceAlertCompleted = true;
                        lastTransitionReason = "secret_alert_completed";
                        completedAlertTcs = DetachPendingAlertTcsLocked();
                        enteredSecretActive = true;
                    }
                }

                // 2. Check inactivity lease TTL (recovers safely if agent crashed/aborted without closing GABS)
                float effectiveLease = DebugLeaseOverrideSeconds.HasValue ? Mathf.Max(0.01f, DebugLeaseOverrideSeconds.Value) : leaseDurationSeconds;
                if (leaseStopwatch.IsRunning && leaseStopwatch.Elapsed.TotalSeconds >= effectiveLease)
                {
                    autoEndReason = "lease_expired";
                }

                // 3. Optional GABS/GABP client disconnect monitoring (with short grace window for reconnects)
                if (autoEndReason == null && gabsConnectedAtSessionStart)
                {
                    int? liveClients = TryReadGabpSessionCount();
                    if (liveClients.HasValue)
                    {
                        if (liveClients.Value <= 0)
                        {
                            if (!disconnectGraceStopwatch.IsRunning)
                                disconnectGraceStopwatch.Restart();
                            else if (disconnectGraceStopwatch.Elapsed.TotalSeconds >= Mathf.Max(0.01f, DisconnectGraceSecondsOverride))
                                autoEndReason = "gabs_disconnected";
                        }
                        else if (disconnectGraceStopwatch.IsRunning)
                        {
                            disconnectGraceStopwatch.Reset();
                        }
                    }
                }
            }

            if (enteredSecretActive)
            {
                // Switch UI and options cleanly onto the freshly created isolated sandbox profiles
                ProfileManager.ResetViewedProfileToActive();
                SecretOptionsEngine.NotifyEffectiveOptionsChanged();
                Log.Message($"[SpoilCheck.Testing] SPOILER ALERT finished; SecretTesting sandbox active (session='{currentSessionId}', seq={secretSequenceIndex}).");
            }

            if (completedAlertTcs != null)
            {
                completedAlertTcs.TrySetResult(new SecretAlertWaitResult
                {
                    Ready = true,
                    CompletedNormally = true,
                    Cancelled = false,
                    Status = GetStatus()
                });
            }

            if (autoEndReason != null)
            {
                EndSession(autoEndReason);
            }
        }

        public static TestSessionStatusSnapshot GetStatus()
        {
            lock (sync)
                return BuildStatusLocked();
        }

        public static void TrackTestLetter(Letter letter)
        {
            if (letter == null)
                return;
            lock (sync)
            {
                if (effectivePhase == SpoilCheckTestPhase.SecretTestingActive)
                    trackedTestLetters.Add(letter);
            }
        }

        public static void RecordDiscoveryInCurrentSequence()
        {
            lock (sync)
            {
                if (effectivePhase == SpoilCheckTestPhase.SecretTestingActive)
                    discoveriesInCurrentSequence++;
            }
        }

        /// <summary>
        /// Called when a save is loaded or a new game starts.
        /// Strips any test-session letters that might have been persisted into a save file if saved mid-test,
        /// and keeps an active SecretTesting sandbox isolated without touching the loaded real LocalProfile.
        /// </summary>
        public static void OnGameLoadedOrStarted()
        {
            bool isSecretActive;
            lock (sync)
                isSecretActive = effectivePhase == SpoilCheckTestPhase.SecretTestingActive;

            if (!isSecretActive)
                PurgePersistedTestLettersFromLetterStack();
        }

        public static void PurgePersistedTestLettersFromLetterStack()
        {
            var stack = Current.Game != null ? Find.LetterStack : null;
            if (stack == null)
                return;

            var list = stack.LettersListForReading;
            if (list == null || list.Count == 0)
                return;

            var toRemove = new List<Letter>();
            for (int i = 0; i < list.Count; i++)
            {
                var l = list[i];
                if (l is ChoiceLetter_SpoilCheckDiscovery d && d.IsFromTestSession)
                    toRemove.Add(l);
                else if (l is ChoiceLetter_SpoilCheckMissed m && m.IsFromTestSession)
                    toRemove.Add(l);
            }

            for (int i = 0; i < toRemove.Count; i++)
            {
                try { stack.RemoveLetter(toRemove[i]); } catch { }
            }
        }

        private static void StartSecretTestingAlertLocked(bool resetIsolatedProfiles, string reason)
        {
            secretSequenceIndex++;
            alertShownCountInSession++;
            discoveriesInCurrentSequence = 0;
            secretSequenceAlertCompleted = false;
            alertSkippedForCurrentSequence = false;
            currentAlertDurationSeconds = ResolveEffectiveAlertDurationSecondsLocked();
            requestedMode = SpoilCheckTestMode.SecretTesting;
            effectivePhase = SpoilCheckTestPhase.SecretTestingPendingAlert;
            lastTransitionReason = reason;

            if (resetIsolatedProfiles)
            {
                isolatedLocalProfile = null;
                isolatedGlobalProfile = null;
                isolatedPhotosFolder = null;
            }

            pendingAlertTcs = new TaskCompletionSource<SecretAlertWaitResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            alertStopwatch.Restart();
        }

        private static void StartSecretTestingImmediatelyLocked(string reason)
        {
            secretSequenceIndex++;
            discoveriesInCurrentSequence = 0;
            secretSequenceAlertCompleted = true;
            alertSkippedForCurrentSequence = true;
            currentAlertDurationSeconds = ResolveEffectiveAlertDurationSecondsLocked();
            requestedMode = SpoilCheckTestMode.SecretTesting;
            InitializeIsolatedSandboxLocked();
            effectivePhase = SpoilCheckTestPhase.SecretTestingActive;
            alertStopwatch.Reset();
            pendingAlertTcs = null;
            lastTransitionReason = reason;
        }

        private static void InitializeIsolatedSandboxLocked()
        {
            string tag = $"{currentSessionId}_{secretSequenceIndex}";
            isolatedLocalProfile = new SecretProfile
            {
                ProfileId = "test_local_" + tag,
                ProfileName = "Test Sandbox (Local)",
                IsGlobal = false
            };
            isolatedGlobalProfile = new SecretProfile
            {
                ProfileId = "test_global_" + tag,
                ProfileName = "Test Sandbox (Global)",
                IsGlobal = true
            };
            isolatedPhotosFolder = Path.Combine(ProfileManager.PhotosFolder, TestPhotoDirPrefix + tag);
            trackedTestLetters.Clear();
            UI.MainTabWindow_SpoilCheck.MarkContextChanged();
        }

        private static List<Letter> DetachTrackedLettersLocked()
        {
            if (trackedTestLetters.Count == 0)
                return null;
            var copy = new List<Letter>(trackedTestLetters);
            trackedTestLetters.Clear();
            return copy;
        }

        private static TaskCompletionSource<SecretAlertWaitResult> DetachPendingAlertTcsLocked()
        {
            var tcs = pendingAlertTcs;
            pendingAlertTcs = null;
            return tcs;
        }

        private static void CompleteAlertTcsCancelled(TaskCompletionSource<SecretAlertWaitResult> tcs, string reason)
        {
            if (tcs == null)
                return;
            tcs.TrySetResult(new SecretAlertWaitResult
            {
                Ready = false,
                CompletedNormally = false,
                Cancelled = true,
                CancelledReason = reason,
                Status = GetStatus()
            });
        }

        private static void PerformSandboxCleanupOnMainThread(string oldPhotosFolder, List<Letter> lettersToPurge)
        {
            // 1. Purge all test-tagged opportunities, deferred missed batches, Polaroids, and manual viewfinder
            ObservationManager.ClearTestSessionOpportunities();
            MissedOpportunityService.ClearTestSessionPending();
            PolaroidOverlayController.ResetRuntimeState();
            WaylithPhotoCapture.CloseManualViewfinder();
            UI.MainTabWindow_SpoilCheck.ResetStateForContextChange();

            // 2. Remove any Spoil Check letters created during the SecretTesting session
            var stack = Current.Game != null ? Find.LetterStack : null;
            if (stack != null && lettersToPurge != null)
            {
                for (int i = 0; i < lettersToPurge.Count; i++)
                {
                    try
                    {
                        if (lettersToPurge[i] != null)
                            stack.RemoveLetter(lettersToPurge[i]);
                    }
                    catch
                    {
                        // Ignore if already dismissed by player or test
                    }
                }
            }
            PurgePersistedTestLettersFromLetterStack();

            // 3. Delete temporary test photos folder and release cached textures
            if (!string.IsNullOrEmpty(oldPhotosFolder))
                PhotoStorage.CleanupTestSessionPhotos(oldPhotosFolder);

            // 4. Restore real profiles in UI & effective options immediately
            ProfileManager.ResetViewedProfileToActive();
            SecretOptionsEngine.NotifyEffectiveOptionsChanged();
        }

        private static TestSessionStatusSnapshot BuildStatusLocked()
        {
            float alertDuration = effectivePhase == SpoilCheckTestPhase.SecretTestingPendingAlert
                ? Mathf.Max(0.01f, currentAlertDurationSeconds)
                : ResolveEffectiveAlertDurationSecondsLocked();
            float alertRemaining = 0f;
            if (effectivePhase == SpoilCheckTestPhase.SecretTestingPendingAlert && alertStopwatch.IsRunning)
                alertRemaining = Mathf.Max(0f, alertDuration - (float)alertStopwatch.Elapsed.TotalSeconds);

            float leaseRemaining = 0f;
            if (sessionActive && leaseStopwatch.IsRunning)
                leaseRemaining = Mathf.Max(0f, leaseDurationSeconds - (float)leaseStopwatch.Elapsed.TotalSeconds);

            bool ready = effectivePhase != SpoilCheckTestPhase.SecretTestingPendingAlert;

            return new TestSessionStatusSnapshot
            {
                SessionActive = sessionActive,
                SessionId = currentSessionId,
                AgentName = agentName,
                RequestedMode = requestedMode,
                EffectivePhase = effectivePhase,
                Ready = ready,
                AlertActive = effectivePhase == SpoilCheckTestPhase.SecretTestingPendingAlert,
                AlertRemainingSeconds = alertRemaining,
                AlertDurationSeconds = alertDuration,
                ConfiguredAlertDurationSeconds = GetConfiguredAlertDurationSettingSeconds(),
                UserAlertPreferenceEnabled = GetUserSpoilerAlertPreferenceEnabled(),
                AlertSkippedForCurrentSequence = alertSkippedForCurrentSequence,
                AlertShownCountInSession = alertShownCountInSession,
                SecretSequenceIndex = secretSequenceIndex,
                DiscoveriesInCurrentSequence = discoveriesInCurrentSequence,
                LeaseRemainingSeconds = leaseRemaining,
                LeaseDurationSeconds = sessionActive ? leaseDurationSeconds : 0f,
                GabsConnectionObserved = gabsConnectedAtSessionStart,
                IsolatedSandboxActive = effectivePhase == SpoilCheckTestPhase.SecretTestingActive,
                LastTransitionReason = lastTransitionReason
            };
        }

        /// <summary>
        /// Passively reads RimBridgeServer's live GabpServer.SessionCount via cached reflection (zero hard dependency).
        /// Returns null if RimBridgeServer is not installed, not started, or its internals changed.
        /// </summary>
        private static int? TryReadGabpSessionCount()
        {
            if (DebugSessionCountProviderOverride != null)
                return DebugSessionCountProviderOverride();

            try
            {
                if (!gabpReflectionProbed)
                {
                    gabpReflectionProbed = true;
                    var assemblies = AppDomain.CurrentDomain.GetAssemblies();
                    for (int i = 0; i < assemblies.Length; i++)
                    {
                        var asm = assemblies[i];
                        if (asm == null || !string.Equals(asm.GetName().Name, "RimBridgeServer", StringComparison.OrdinalIgnoreCase))
                            continue;
                        var startupType = asm.GetType("RimBridgeServer.RimBridgeStartup", throwOnError: false);
                        if (startupType != null)
                        {
                            rimBridgeServerField = startupType.GetField("_server", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                            if (rimBridgeServerField != null)
                                gabpSessionCountProp = rimBridgeServerField.FieldType.GetProperty("SessionCount", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        }
                        break;
                    }
                }

                if (rimBridgeServerField == null || gabpSessionCountProp == null)
                    return null;

                object serverObj = rimBridgeServerField.GetValue(null);
                if (serverObj == null)
                    return null;

                object countObj = gabpSessionCountProp.GetValue(serverObj, null);
                if (countObj is int count)
                    return count;
            }
            catch
            {
                // Fully defensive: never fail Spoil Check if RimBridgeServer internals evolve
            }

            return null;
        }
    }
}
