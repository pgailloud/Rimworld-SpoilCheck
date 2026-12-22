# Anti-Spoiler Testing Protocol for AI Agents (GABS / RimBridgeServer)

This guide defines the official protocol for AI agents (**Gemini**, **Claude Code**, **Codex**, automated harnesses) testing RimWorld 1.7 mods via **GABS** and **RimBridgeServer** alongside **Spoil Check** (`Laurient.SpoilCheck`), without ever spoiling discoveries to a human watching the screen or contaminating real profiles.

---

## 1. Core Principles

1. **GABS Presence ≠ Testing Mode**: Spoil Check always remains in **`Normal`** mode even when RimBridgeServer is loaded and a GABS client is connected. Testing mode only activates when an automated session is explicitly started.
2. **`TechnicalTesting` by Default**: Whenever an automated session is started without specifying a mode, Spoil Check enters **`TechnicalTesting`**.
3. **Dedicated Test Saves Are Mandatory**: Always run automated tests inside an isolated `-savedatafolder` using **dedicated test saves**, never a player's personal save (see §6 *Isolation Boundaries*).
4. **Full Backwards Compatibility**: Compatible mods require zero recompilation or code changes; existing `SpoilCheckBridge.cs` v1.0 / v1.1 / v1.2 integrations work seamlessly.
5. **GABS Remains Strictly Optional**: The `spoilcheck/*` tools live in an optional companion DLL (`1.7/BridgeTools/SpoilCheck.BridgeTools.dll`) that RimWorld ignores completely when RimBridgeServer is not installed.

---

## 2. Operating Modes

| Mode | Purpose | Spoil Check Behavior |
|---|---|---|
| **`Normal`** | Standard play | Normal Spoil Check behavior on real Local and Global profiles. |
| **`TechnicalTesting`** *(default for automated sessions)* | General technical testing (UI, perf, bugs, pathing, rendering…) | Completely suppresses discovery recording, letters (discovery, encounter, missed opportunity), Polaroid animations, shutter/paper sounds, photo capture, Universal Guide consumption, secret option unlocks/mutations, progression updates, and secret DevMode logs. |
| **`SecretTesting`** | Dedicated discovery system testing | Displays an in-game **`SPOILER ALERT`** warning (*"Secrets are about to be revealed. Look away now!"*) for the user-configured duration (**5 s** default or **10 s**, including while paused and on the main menu) unless disabled via user settings or `showSpoilerAlert: false`, then runs the full discovery pipeline inside an **isolated sandbox** (ephemeral in-memory profiles + temporary photo folder purged automatically). |

---

## 3. `SPOILER ALERT`, User Preferences & Mandatory `ready: true` Rule

### User Settings ("Automated Testing" section in Spoil Check Mod Settings)
- **Show anti-spoiler warnings**: enabled by default.
- **Warning duration**: **5 seconds** (default) or **10 seconds** (hidden when warnings are disabled).

### Behavior When Entering `SecretTesting`

1. When warnings are enabled (or forced), Spoil Check renders **`SPOILER ALERT`** (*"Secrets are about to be revealed. Look away now!"*) for the configured real-time duration (**5 s** or **10 s**, independent of pause and game speed) with countdown, progress bar, and *Return to Normal* button. It **never** reveals the mod name, secret title, or secret ID.
2. While the countdown is running (`effectivePhase == "SecretTestingPendingAlert"`, `ready == false`), Spoil Check strictly blocks its own discoveries, letters, and Polaroids.
3. **Mandatory Agent Rule**: **Agents MUST wait for `ready: true` before executing any action that could visually reveal a secret on screen** (mod event, visual debug action, secret entity spawn, dialog, etc.). While Spoil Check blocks its own notifications during the countdown, it cannot stop third-party mods from rendering their own visual effects if an agent triggers them prematurely.
4. **Do not confuse `showSpoilerAlert` with `waitForAlert`**:
   - **`showSpoilerAlert`** (`bool?`, optional) controls **whether the alert is shown**:
     - *Omitted (`null`)*: honors the user's Spoil Check preference (*Show anti-spoiler warnings*).
     - *`false`*: starts `SecretTesting` immediately (`ready: true`) while preserving **full sandbox isolation**. **AI agents MUST NEVER pass `showSpoilerAlert: false` on their own — only when explicitly requested by the author.**
     - *`true`*: forces the alert for the user's configured duration (`5 s` or `10 s`), even if warnings are disabled in settings.
   - **`waitForAlert`** (`bool`, default `true`) controls **whether the GABS tool awaits an active countdown asynchronously** before returning (`ready: true`). Pass `false` only to inspect/capture the overlay mid-countdown.
5. **Clean Async Cancellation**: If the alert or session is cancelled mid-countdown (mode switched to `TechnicalTesting`, `end_test_session`, human clicking *Return to Normal*, or client cancellation), the async wait completes **immediately and cleanly** with `ready: false, alertWaitCancelled: true` (never hangs or throws unhandled errors).
6. **Once per Continuous Sequence**: The alert is shown **only once** for an entire continuous `SecretTesting` sequence (even across 30+ consecutive discoveries; redundant `set_test_mode("SecretTesting")` calls do not re-trigger it). Leaving `SecretTesting` (`→ TechnicalTesting`, `→ Normal`, or ending the session) automatically **re-arms** the alert for the next distinct sequence.

---

## 4. GABS Tool Reference (`spoilcheck/*`)

When `RimBridgeServer` is active, five top-level GABP tools are exposed via `games_call_tool`:

### `spoilcheck/begin_test_session`
Starts an explicit automated testing session.
- `agentName` (`string`, optional): Caller identifier (`"Gemini"`, `"ClaudeCode"`, `"Codex"`, etc.).
- `mode` (`string`, default `"TechnicalTesting"`): `"TechnicalTesting"` or `"SecretTesting"`.
- `leaseSeconds` (`int`, default `900`, range `30..7200`): Inactivity TTL before automatic fallback to `Normal`.
- `waitForAlert` (`bool`, default `true`): When an alert is displayed for `SecretTesting`, asynchronously waits for it to finish before returning `ready: true`. Distinct from `showSpoilerAlert`; only pass `false` to inspect the overlay mid-countdown — **never trigger revealing actions before `ready: true`**.
- `resetIsolatedProfiles` (`bool`, default `true`): Starts with clean ephemeral sandbox profiles.
- `showSpoilerAlert` (`bool?`, optional, omitted/`null` by default): omitted = honors user settings; `false` = starts `SecretTesting` immediately inside the isolated sandbox *(only when explicitly requested by the author)*; `true` = forces the alert for the configured duration (`5 s` or `10 s`).

### `spoilcheck/set_test_mode`
Switches the active test mode (`"Normal"`, `"TechnicalTesting"`, or `"SecretTesting"`).
- `mode` (`string`, required)
- `waitForAlert` (`bool`, default `true`, distinct from `showSpoilerAlert`)
- `resetIsolatedProfiles` (`bool`, default `false`)
- `showSpoilerAlert` (`bool?`, optional, omitted/`null` by default): omitted = honors user settings; `false` = immediate isolated start *(only when explicitly requested by the author)*; `true` = forces alert for the configured duration (`5 s` or `10 s`).

### `spoilcheck/heartbeat_test_session`
Refreshes the inactivity lease during long test runs.
- `extendLeaseSeconds` (`int`, optional, `30..7200`)

### `spoilcheck/end_test_session`
Cleanly ends the session, purges ephemeral profiles, temporary photos, test opportunities, pending deferred notifications, test letters, and Polaroids, and restores `Normal` mode.
- `reason` (`string`, default `"explicit_end"`)

### `spoilcheck/get_test_session_status`
Read-only, strictly non-revealing status snapshot (never includes sensitive mod names, secret titles, or secret IDs).

Common response fields: `success`, `ready`, `waitedForAlert`, `alertWaitCancelled`, `alertCancelReason`, `sessionActive`, `sessionId`, `agentName`, `mode`, `effectivePhase`, `alertActive`, `alertRemainingSeconds`, `alertDurationSeconds`, `configuredAlertDurationSeconds`, `userAlertPreferenceEnabled`, `alertSkipped`, `alertShownCountInSession`, `secretSequenceIndex`, `discoveriesInCurrentSequence`, `leaseRemainingSeconds`, `gabsConnectionObserved`, `isolatedSandboxActive`, `lastTransitionReason`.

### Fallback Without Companion (`DebugActions`)
If the companion DLL is unavailable, fallback actions exist under the `SpoilCheck Testing` debug category (`Begin TechnicalTesting Session`, `Switch to SecretTesting (5s SPOILER ALERT)`, `End Test Session (Return to Normal)`, `Log Test Session Status`).

---

## 5. Recommended Agent Workflows

### Case A — Ordinary Technical Test (Default)

```text
1. games_call_tool(tool="spoilcheck/begin_test_session", arguments={"agentName": "Codex"})
   -> mode = "TechnicalTesting", ready = true
2. Run technical tests (combat, UI, perf, pathing, AI, etc.)
   -> Zero discoveries, letters, Polaroids, or secret option unlocks can occur.
3. (Always in a finally / cleanup step)
   games_call_tool(tool="spoilcheck/end_test_session", arguments={})
   -> mode = "Normal"
```

### Case B — Mixed Run (Technical Setup Followed by Discovery Tests)

```text
1. games_call_tool(tool="spoilcheck/begin_test_session", arguments={"agentName": "ClaudeCode"})
   -> TechnicalTesting active
2. Prepare map / load dedicated test save / run technical checks.
3. Switch to SecretTesting:
   games_call_tool(tool="spoilcheck/set_test_mode", arguments={"mode": "SecretTesting", "waitForAlert": true})
   -> In-game SPOILER ALERT displays for 5.0 real-time seconds (even while paused).
   -> Verify `ready == true` before triggering any revealing action!
4. Run as many discovery tests as needed (e.g., 30 consecutive secrets):
   -> Shown only once for the entire sequence; isolated from real profiles.
5. Switch back to TechnicalTesting or end the session:
   games_call_tool(tool="spoilcheck/end_test_session", arguments={})
```

---

## 6. Isolation, Crash Recovery & Known Boundaries

### What Spoil Check Isolates and Cleans Automatically
- **Local & Global Profiles**: In `SecretTesting`, reads/writes target ephemeral in-memory profiles (`test_local_*`, `test_global_*`). `GlobalProfile.xml` is never overwritten and `.rws` saves always serialize the real `LocalProfile`.
- **Photographs**: Stored in `SpoilCheck/Photos/_TestSession_<id>/`, automatically deleted on leaving `SecretTesting` and on startup after any crash.
- **Opportunities & Deferred Notifications**: Every opportunity, deferred missed-opportunity batch (`PendingMissed`), and Polaroid carries a `(sessionId:sequenceIndex)` context token. On exit, test-tagged items are purged and context checks guarantee they can **never** contaminate real profiles later.
- **Spoil Check Letters**: Letters emitted in `SecretTesting` are removed from `LetterStack` on session end; if a save was written mid-test, they carry `isFromTestSession` and are automatically purged on reload in `Normal` mode.
- **Triple Recovery Safety Net**:
  1. **100% in-memory state** (never written to `ModSettings`, `GlobalProfile.xml`, or `.rws`) → crashes/restarts always resume in `Normal`.
  2. **Passive GABS/GABP disconnect watch**: If the session began with a connected client and GABP session count drops to `0` for `> 3.0s`, Spoil Check automatically reverts to `Normal`.
  3. **Inactivity lease TTL** (`15 min` default, refreshed on every tool call/heartbeat) + **clickable in-game `Normal` button** for immediate human override.

### Isolation Boundaries (RimWorld Simulation) — Why Dedicated Test Saves Are Mandatory
Spoil Check completely isolates its own state, but **does not roll back RimWorld's world simulation**:
1. **Mid-test saves**: While real Spoil Check profiles stay untouched and test Spoil Check letters are purged on reload in `Normal` mode, other RimWorld state (third-party mod letters, map events, pawn changes) will be written to the `.rws`.
2. **Physical Universal Guide consumption**: In `SecretTesting`, consuming a `SpoilCheck_UniversalGuide` destroys the actual `Thing` on the active map (in `TechnicalTesting`, consumption is blocked).
3. **Gameplay effects of secret options**: If a `SecretTesting` test unlocks and alters a secret option and advances simulation ticks, gameplay effects already applied to the colony by the tested mod persist on that map.

**Hard Rule**: Always execute automated GABS tests inside an isolated save-data folder using **dedicated test saves**, never a player's real playthrough save.
