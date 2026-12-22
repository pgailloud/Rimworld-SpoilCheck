using System;
using System.Threading;
using System.Threading.Tasks;
using RimBridgeServer.Sdk;
using SpoilCheck.Testing;

namespace SpoilCheck.BridgeTools
{
    /// <summary>
    /// Optional RimBridgeServer / GABS companion toolset for Spoil Check anti-spoiler automated testing.
    /// Loaded automatically by RimBridgeServer from 1.7/BridgeTools/ when RimBridgeServer is active,
    /// and completely ignored by RimWorld when RimBridgeServer is not installed.
    /// </summary>
    public sealed class SpoilCheckTestSessionTools
    {
        [Tool(
            "spoilcheck/begin_test_session",
            Title = "Begin Spoil Check Test Session",
            Description = "Starts an explicit automated testing session in Spoil Check. Defaults to TechnicalTesting (all discovery recording, letters, Polaroids, option unlocks, and progression updates suppressed). If mode='SecretTesting', honors user settings (or optional showSpoilerAlert override) for the real-time SPOILER ALERT (5s or 10s, works while paused) and waits until ready=true by default when an alert is shown.",
            ResultDescription = "Current non-revealing Spoil Check test session status snapshot.")]
        public async Task<object> BeginTestSession(
            IRimBridgeContext ctx,
            CancellationToken cancellationToken,
            [ToolParameter(Description = "Optional identifier of the calling AI agent or test harness (e.g. 'Gemini', 'ClaudeCode', 'Codex').", Required = false)]
            string agentName = null,
            [ToolParameter(Description = "Initial test mode: 'TechnicalTesting' (default, anti-spoiler) or 'SecretTesting' (isolated discovery sandbox).", Required = false, DefaultValue = "TechnicalTesting")]
            string mode = "TechnicalTesting",
            [ToolParameter(Description = "Inactivity lease timeout in seconds before automatic fallback to Normal (default 900s, range 30..7200).", Required = false, DefaultValue = 900)]
            int leaseSeconds = 900,
            [ToolParameter(Description = "When an alert is displayed for SecretTesting, wait asynchronously for it to finish before returning ready=true (default true). Distinct from showSpoilerAlert; agents MUST still wait for ready=true before any revealing action.", Required = false, DefaultValue = true)]
            bool waitForAlert = true,
            [ToolParameter(Description = "Reset ephemeral isolated test profiles when starting (default true).", Required = false, DefaultValue = true)]
            bool resetIsolatedProfiles = true,
            [ToolParameter(Description = "Optional override controlling whether the SPOILER ALERT is shown when entering SecretTesting. Omitted (null): honor user's Spoil Check settings. false: start SecretTesting immediately (AI agents MUST ONLY pass false when explicitly requested by the author). true: force the alert for the configured duration (5s or 10s). Distinct from waitForAlert.", Required = false)]
            bool? showSpoilerAlert = null)
        {
            if (!TryParseMode(mode, out var parsedMode))
                return BuildError("invalid_mode", $"Unsupported mode '{mode}'. Valid values: Normal, TechnicalTesting, SecretTesting.");

            var status = await ctx.MainThread.InvokeAsync(
                () => SpoilCheckTestSessionManager.BeginSession(agentName, parsedMode, leaseSeconds, resetIsolatedProfiles, showSpoilerAlert),
                cancellationToken).ConfigureAwait(false);

            if (parsedMode == SpoilCheckTestMode.SecretTesting && waitForAlert && !status.Ready)
            {
                var waitResult = await SpoilCheckTestSessionManager.WaitForSecretAlertAsync(cancellationToken).ConfigureAwait(false);
                return BuildPayload(waitResult.Status, waitedForAlert: true, alertWaitCancelled: waitResult.Cancelled, alertCancelReason: waitResult.CancelledReason);
            }

            return BuildPayload(status, waitedForAlert: false, alertWaitCancelled: false, alertCancelReason: null);
        }

        [Tool(
            "spoilcheck/set_test_mode",
            Title = "Set Spoil Check Test Mode",
            Description = "Switches the active Spoil Check test session mode between 'Normal', 'TechnicalTesting', and 'SecretTesting'. Entering a new SecretTesting sequence displays a real-time SPOILER ALERT (5s or 10s per user preference, once per continuous sequence) unless disabled via user settings or explicit showSpoilerAlert=false. Calling SecretTesting while already active continues the sequence without repeating the alert.",
            ResultDescription = "Updated non-revealing Spoil Check test session status snapshot.")]
        public async Task<object> SetTestMode(
            IRimBridgeContext ctx,
            CancellationToken cancellationToken,
            [ToolParameter(Description = "Target mode: 'Normal', 'TechnicalTesting', or 'SecretTesting'.", Required = true)]
            string mode,
            [ToolParameter(Description = "When an alert is displayed for SecretTesting, wait asynchronously for it to finish before returning ready=true (default true). Distinct from showSpoilerAlert.", Required = false, DefaultValue = true)]
            bool waitForAlert = true,
            [ToolParameter(Description = "Optional: reset ephemeral isolated profiles when continuing SecretTesting (default false).", Required = false, DefaultValue = false)]
            bool resetIsolatedProfiles = false,
            [ToolParameter(Description = "Optional override controlling whether the SPOILER ALERT is shown when entering SecretTesting. Omitted (null): honor user's Spoil Check settings. false: start SecretTesting immediately (AI agents MUST ONLY pass false when explicitly requested by the author). true: force the alert for the configured duration (5s or 10s). Distinct from waitForAlert.", Required = false)]
            bool? showSpoilerAlert = null)
        {
            if (!TryParseMode(mode, out var parsedMode))
                return BuildError("invalid_mode", $"Unsupported mode '{mode}'. Valid values: Normal, TechnicalTesting, SecretTesting.");

            var status = await ctx.MainThread.InvokeAsync(
                () => SpoilCheckTestSessionManager.SetMode(parsedMode, resetIsolatedProfiles, showSpoilerAlert: showSpoilerAlert),
                cancellationToken).ConfigureAwait(false);

            if (parsedMode == SpoilCheckTestMode.SecretTesting && waitForAlert && !status.Ready)
            {
                var waitResult = await SpoilCheckTestSessionManager.WaitForSecretAlertAsync(cancellationToken).ConfigureAwait(false);
                return BuildPayload(waitResult.Status, waitedForAlert: true, alertWaitCancelled: waitResult.Cancelled, alertCancelReason: waitResult.CancelledReason);
            }

            return BuildPayload(status, waitedForAlert: false, alertWaitCancelled: false, alertCancelReason: null);
        }

        [Tool(
            "spoilcheck/heartbeat_test_session",
            Title = "Heartbeat Spoil Check Test Session",
            Description = "Refreshes the inactivity lease of an active Spoil Check test session and returns its current non-revealing status.",
            ResultDescription = "Updated non-revealing Spoil Check test session status snapshot.")]
        public async Task<object> HeartbeatTestSession(
            IRimBridgeContext ctx,
            CancellationToken cancellationToken,
            [ToolParameter(Description = "Optional new lease timeout in seconds (range 30..7200).", Required = false)]
            int? extendLeaseSeconds = null)
        {
            var status = await ctx.MainThread.InvokeAsync(
                () => SpoilCheckTestSessionManager.Heartbeat(extendLeaseSeconds),
                cancellationToken).ConfigureAwait(false);
            return BuildPayload(status, waitedForAlert: false, alertWaitCancelled: false, alertCancelReason: null);
        }

        [Tool(
            "spoilcheck/end_test_session",
            Title = "End Spoil Check Test Session",
            Description = "Cleanly ends the active Spoil Check test session, purges ephemeral SecretTesting profiles, temporary photos, test opportunities, pending deferred notifications, and test letters, and restores Normal mode.",
            ResultDescription = "Restored Normal-mode Spoil Check status snapshot.")]
        public async Task<object> EndTestSession(
            IRimBridgeContext ctx,
            CancellationToken cancellationToken,
            [ToolParameter(Description = "Optional reason tag for diagnostics (default 'explicit_end').", Required = false, DefaultValue = "explicit_end")]
            string reason = "explicit_end")
        {
            var status = await ctx.MainThread.InvokeAsync(
                () => SpoilCheckTestSessionManager.EndSession(reason),
                cancellationToken).ConfigureAwait(false);
            return BuildPayload(status, waitedForAlert: false, alertWaitCancelled: false, alertCancelReason: null);
        }

        [Tool(
            "spoilcheck/get_test_session_status",
            Title = "Get Spoil Check Test Session Status",
            Description = "Reads the current non-revealing Spoil Check anti-spoiler test session state without mutating game state.",
            ResultDescription = "Current non-revealing Spoil Check test session status snapshot.")]
        public object GetTestSessionStatus()
        {
            var status = SpoilCheckTestSessionManager.GetStatus();
            return BuildPayload(status, waitedForAlert: false, alertWaitCancelled: false, alertCancelReason: null);
        }

        private static bool TryParseMode(string raw, out SpoilCheckTestMode mode)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                mode = SpoilCheckTestMode.TechnicalTesting;
                return true;
            }

            string normalized = raw.Trim();
            if (string.Equals(normalized, "Normal", StringComparison.OrdinalIgnoreCase))
            {
                mode = SpoilCheckTestMode.Normal;
                return true;
            }
            if (string.Equals(normalized, "TechnicalTesting", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(normalized, "Technical", StringComparison.OrdinalIgnoreCase))
            {
                mode = SpoilCheckTestMode.TechnicalTesting;
                return true;
            }
            if (string.Equals(normalized, "SecretTesting", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(normalized, "Secret", StringComparison.OrdinalIgnoreCase))
            {
                mode = SpoilCheckTestMode.SecretTesting;
                return true;
            }

            mode = SpoilCheckTestMode.Normal;
            return false;
        }

        private static object BuildError(string code, string message)
        {
            return new
            {
                success = false,
                errorCode = code,
                error = message,
                status = BuildStatusDto(SpoilCheckTestSessionManager.GetStatus())
            };
        }

        private static object BuildPayload(TestSessionStatusSnapshot s, bool waitedForAlert, bool alertWaitCancelled, string alertCancelReason)
        {
            return new
            {
                success = true,
                ready = s.Ready,
                waitedForAlert,
                alertWaitCancelled,
                alertCancelReason,
                sessionActive = s.SessionActive,
                sessionId = s.SessionId,
                agentName = s.AgentName,
                mode = s.RequestedMode.ToString(),
                effectivePhase = s.EffectivePhase.ToString(),
                alertActive = s.AlertActive,
                alertRemainingSeconds = Math.Round(s.AlertRemainingSeconds, 2),
                alertDurationSeconds = Math.Round(s.AlertDurationSeconds, 2),
                configuredAlertDurationSeconds = s.ConfiguredAlertDurationSeconds,
                userAlertPreferenceEnabled = s.UserAlertPreferenceEnabled,
                alertSkipped = s.AlertSkippedForCurrentSequence,
                alertShownCountInSession = s.AlertShownCountInSession,
                secretSequenceIndex = s.SecretSequenceIndex,
                discoveriesInCurrentSequence = s.DiscoveriesInCurrentSequence,
                leaseRemainingSeconds = Math.Round(s.LeaseRemainingSeconds, 1),
                leaseDurationSeconds = Math.Round(s.LeaseDurationSeconds, 1),
                gabsConnectionObserved = s.GabsConnectionObserved,
                isolatedSandboxActive = s.IsolatedSandboxActive,
                lastTransitionReason = s.LastTransitionReason
            };
        }

        private static object BuildStatusDto(TestSessionStatusSnapshot s)
        {
            return new
            {
                sessionActive = s.SessionActive,
                mode = s.RequestedMode.ToString(),
                effectivePhase = s.EffectivePhase.ToString(),
                ready = s.Ready,
                alertActive = s.AlertActive,
                alertRemainingSeconds = Math.Round(s.AlertRemainingSeconds, 2)
            };
        }
    }
}
