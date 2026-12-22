using System;

namespace SpoilCheck.Testing
{
    /// <summary>
    /// High-level testing mode for automated agents driving RimWorld (GABS / RimBridgeServer).
    /// Strictly runtime-only (never persisted to ModSettings, GlobalProfile.xml, or colony save files).
    /// </summary>
    public enum SpoilCheckTestMode
    {
        /// <summary>Normal Spoil Check gameplay behavior.</summary>
        Normal = 0,

        /// <summary>
        /// Suppresses all discovery recording, notifications, letters, Polaroids, option unlocks,
        /// progression updates, and secret DevMode logs while automated technical tests run.
        /// Default mode when an automated test session is explicitly started.
        /// </summary>
        TechnicalTesting = 1,

        /// <summary>
        /// Full discovery pipeline testing inside an ephemeral, isolated in-memory profile & temporary
        /// photo sandbox, preceded by a mandatory 5-second real-time SPOILER ALERT warning.
        /// </summary>
        SecretTesting = 2
    }

    /// <summary>
    /// Effective runtime state of the anti-spoiler test session state machine.
    /// </summary>
    public enum SpoilCheckTestPhase
    {
        Normal = 0,
        TechnicalTesting = 1,
        SecretTestingPendingAlert = 2,
        SecretTestingActive = 3
    }

    /// <summary>
    /// Non-revealing status snapshot returned to GABS/RimBridgeServer tools and diagnostics.
    /// Never contains any mod secret title, hint, reveal, or secret ID.
    /// </summary>
    public sealed class TestSessionStatusSnapshot
    {
        public bool SessionActive;
        public string SessionId;
        public string AgentName;
        public SpoilCheckTestMode RequestedMode;
        public SpoilCheckTestPhase EffectivePhase;

        /// <summary>
        /// True when the requested mode is fully active and safe for the agent to proceed.
        /// Specifically, during SecretTestingPendingAlert this is FALSE until the full 5.0s real-time
        /// SPOILER ALERT has elapsed.
        /// </summary>
        public bool Ready;

        public bool AlertActive;
        public float AlertRemainingSeconds;
        public float AlertDurationSeconds;
        public int ConfiguredAlertDurationSeconds;
        public bool UserAlertPreferenceEnabled;
        public bool AlertSkippedForCurrentSequence;
        public int AlertShownCountInSession;
        public int SecretSequenceIndex;
        public int DiscoveriesInCurrentSequence;
        public float LeaseRemainingSeconds;
        public float LeaseDurationSeconds;
        public bool GabsConnectionObserved;
        public bool IsolatedSandboxActive;
        public string LastTransitionReason;
    }

    /// <summary>
    /// Result of awaiting completion of the 5-second SPOILER ALERT before entering SecretTestingActive.
    /// Completes cleanly (never hangs) if the alert finishes, is cancelled, or the session ends early.
    /// </summary>
    public sealed class SecretAlertWaitResult
    {
        public bool Ready;
        public bool CompletedNormally;
        public bool Cancelled;
        public string CancelledReason;
        public TestSessionStatusSnapshot Status;
    }
}
