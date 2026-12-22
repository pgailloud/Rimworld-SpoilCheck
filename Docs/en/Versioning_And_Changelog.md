# API Versioning & Compatibility Rules

---

## Compatibility Rules (SemVer ABI)

`SpoilCheckAbiV1` and `SpoilCheckApiV1` expose two version constants:
- **`ApiMajorVersion`**: Incremented only on breaking ABI/semantic changes. A `SpoilCheckBridge.cs` targeting `Major == 1` cleanly transitions to `BridgeStatus.IncompatibleVersion` against a future `Major == 2` without crashing the host mod.
- **`ApiMinorVersion`**: Incremented for backwards-compatible additions. Existing methods within a major version preserve exact primitive signatures and semantics.

### Manifest Schema (`schemaVersion`)
- `SpoilCheckTextGen` strictly validates `schemaVersion`. V1 supports `schemaVersion="1"`.

---

## Changelog

### v1.1.2 — First Public Release Stabilization (API / ABI v1.2)
- **Default anti-spoiler *Discovered* filter & context-safe reset**: the main Spoil Check tab defaults to the existing **Discovered** filter (`SecretDisplayState.Discovered`), hides empty categories, empty mods, and undiscovered `/total` denominators whenever filtered away from *All states* / *Hidden*, and resets filters, search, selections, and scroll positions before rendering on any context change (Local ↔ Global switch, new game, save load including same colony, return to main menu, or test session transitions), while preserving voluntary filters when closing/reopening the tab within the same colony and profile.
- **Targeted letter focus without spoiler leaks**: clicking *Open Spoil Check card* from a *Spoiled! and encountered* letter switches strictly to that secret's own non-hidden state filter rather than switching to *All states*.
- **Main-menu `Current.Game != null` guard in `SpoilCheckTestSessionManager`**: prevents a `NullReferenceException` on `Find.LetterStack` when ending a test session from the Entry screen.
- **Player/developer split, clean Release binaries & visual identity**: deterministic `Release` builds with zero embedded local `.pdb` paths (`DebugType=none`, `DebugSymbols=false`, `PathMap`), MIT `LICENSE`, finalized Steam Workshop `About/Preview.png` and cohesive `About/ModIcon.png`, internal QA runners gated behind `#if SPOILCHECK_QA`, streamlined 20-file player distribution with dedicated bilingual player README (`Docs/Distribution/README_Player.md` staged as `README.md`; `Source/`, `PublicBridge/`, and `Docs/` hosted separately on GitHub), upgraded `Tools/BuildReleasePackage.ps1` generating and post-ZIP verifying both `SpoilCheck-1.1.2.zip` and `SpoilCheck-DemoMods-1.1.2.zip` (archive integrity, per-file SHA-256 parity, ASCII/UTF-16 binary scan, XML validity, and link checks), and bilingual [DemoMods.md](DemoMods.md) guides.
- **Full backwards compatibility**: API/ABI remains strictly **v1.2**, compatible with all existing v1.0 / v1.1 / v1.2 bridges and optional `SpoilCheck.BridgeTools.dll`.

### v1.1.1 — Anti-Spoiler Automated Testing Mode for AI Agents (GABS / RimBridgeServer)
- **`Normal`, `TechnicalTesting`, and `SecretTesting` modes**: strictly in-memory `SpoilCheckTestSessionManager` never auto-enabled by GABS presence/connection; explicit automated sessions default to `TechnicalTesting`.
- **In-game real-time `SPOILER ALERT` overlay (5 s or 10 s)**: simplified message (*"Secrets are about to be revealed. Look away now!"* / *« Des secrets vont être révélés. Détournez le regard ! »*), "Automated Testing" section in Spoil Check mod settings (*Show anti-spoiler warnings* enabled by default + configurable **5 s** default or **10 s** duration hidden when disabled), optional `showSpoilerAlert` parameter (distinct from `waitForAlert`) on `begin_test_session` and `set_test_mode`, works in-game (including while paused) and on the main menu, strictly non-revealing, shown once per continuous `SecretTesting` sequence and re-armed on every new distinct sequence.
- **Sandbox isolation & anti-contamination**: ephemeral in-memory Local & Global profiles, temporary `Photos/_TestSession_<id>/` folder auto-purged on exit and startup crash recovery, session context tokens on opportunities / deferred missed notifications / Polaroids preventing post-closure contamination of real profiles, and `isFromTestSession` letter tagging with automatic reload purge in `Normal` mode.
- **Optional GABS companion** (`1.7/BridgeTools/SpoilCheck.BridgeTools.dll`, zero dependency in `SpoilCheck.dll`): `spoilcheck/begin_test_session`, `spoilcheck/set_test_mode`, `spoilcheck/heartbeat_test_session`, `spoilcheck/end_test_session`, `spoilcheck/get_test_session_status` + fallback `DebugActions`, plus triple recovery safety net (RAM-only state + GABP disconnect watch with 3s grace + inactivity TTL + clickable in-game button).
- **Full backwards compatibility**: zero ABI changes for existing `SpoilCheckBridge.cs` v1.0 / v1.1 / v1.2 bridges. See [Anti-Spoiler Testing Protocol for AI Agents](Agent_Testing_Protocol.md).

### v1.1.0 — V1.1 Update (ABI / API v1.2, backwards-compatible with v1.0 / v1.1)
- **Part A — Universal Field Guide Spawn Frequency (`0–500%`, default `100%`)**:
  - Added baseline-driven, non-cumulative `UniversalGuideLootController` targeting strictly loot entries that exclusively produce `SpoilCheck_UniversalGuide` (with reference deduplication, effective immediately on future loot rolls without restarting).
  - Dynamic scroll height in Spoil Check mod settings, full EN/FR localization, and `Laurient.SpoilCheck` packageId alignment.
- **Part B — v1.2 Secret Options, Presets, Formatting & Voluntary Migration**:
  - Added `ConfigureOptionMetadata`, `SetUnlockedBool/Int/Float/String`, `ResetUnlockedOption`, `ResetUnlockedOptionsForMod`, `ReportStandaloneOptionValue`, `TryImportStandaloneOption`, `ImportUnlockedStandaloneOptionsForMod`.
  - Added `BridgeFloatDisplayMode` (`Raw`, `PercentRatio`, `PercentDirect`, `Multiplier`) and zero-`CS0121` struct overloads (`BridgeFloatOptionFormat`, `BridgeIntOptionFormat`) supporting configurable step, localized EN/FR formatting/punctuation, standalone tooltips, sober locked-customization notice, and voluntary import (per-option + grouped confirmation with live re-validation).
- **Part C — Discovery Conditions, Dependencies & Diagnostics**:
  - Added `<AnyRequiredMods>` (OR logic alongside `<RequiredMods>`, properly integrated with `Interaction`) and `<PrerequisiteFlags>` (explicit mandatory AND gate before `ObservationFlags`), with safe degradation on older v1.0/v1.1 hosts (refused with warning rather than silently dropping restrictions).
  - Added `SubscribeBridgeReady`, `GetActiveOpportunityCount`, and `GetActiveOpportunitySecretIds`.
- **Part D — `SpoilCheckTextGen` v1.1.0**:
  - Preserved checkboxes by stable ID in `01-DECOUVERTE.md`, collapsible `<details>` in `02`/`03`, aggregated stats, optional `<Metadata>` and developer-only `<DevNotes>` (strictly excluded from shipped game files), strict 3-tier confidentiality, and community builds without a local clone (`<SpoilCheckSkipCodeGen>`).
- **Part G — Third-Party Integration Compatibility Manager**:
  - Permanent ABI-major-independent reporting endpoint (`SpoilCheck.Compat.SpoilCheckCompatEndpoint`), legacy v1.0/v1.1 bridge scanner (supported older bridges are never flagged incompatible; detection limits documented), grouped cross-session persistent player notification with tailored recommendation (*Update Spoil Check* vs *Contact mod author*), and *Mod Compatibility* diagnostics section in settings with sanitized clipboard export containing zero secret IDs or content.

### v1.0.2 — Public Bridge / Docs Alignment & Minimum Attentive Duration (SC-06 to SC-08, T9)
- **SC-06 (`SpoilCheckBridge.ConfigureSecretAttentiveMode`)**: Exposed `bool ConfigureSecretAttentiveMode(string secretId, bool cumulative)` directly on the zero-reference public bridge with deferred startup queueing (replayed after `RegisterSecret`), safe `false` fallback when Spoil Check is absent, and ABI v1.0 compatibility.
- **SC-07 (`RegisterPhotoVisualDrawer`)**: Aligned FR/EN API documentation with the actual `void RegisterPhotoVisualDrawer(string modPackageId, Action<Map, CellRect> drawer)` signature.
- **SC-08 (Minimum observable duration for `Attentive` opportunities)**: An opportunity requiring sustained `Attentive` observation now emits a missed-opportunity letter only if the player actually had at least `AttentiveDurationSeconds` of unobstructed real time (including while paused, suspended when menus obscure the scene) with non-visual prerequisites satisfied.
- **T9 (`Tests/PublicBridgeDocConformance`)**: Added a dedicated compile-conformance test project consuming exclusively `PublicBridge/SpoilCheckBridge.cs` (`TreatWarningsAsErrors=true`, zero reference to `SpoilCheck.dll`) that locks every documented v1.0 and v1.1 public signature.

### v1.0.1 — Technical Consolidation (ABI / API v1.1, backwards-compatible with v1.0)
- **SC-01 — Side-effect-free photo capture & recursion guard**:
  - Removed the `MapComponentUpdate()` loop from `WaylithPhotoCapture.RenderMapSceneForPhoto`.
  - Added opt-in pure-visual drawer registration `RegisterPhotoVisualDrawer(modPackageId, Action<Map, CellRect>)` (ABI v1.1, optional on v1.0 hosts, isolated and auto-disabled after 3 exceptions).
  - Added strict re-entrancy guard (`PhotoCaptureScope.IsCapturing`), strict enforcement of `EnablePhotoCapture = false` (auto capture and manual viewfinder), and automatic clean closing of the 16:9 viewfinder on map switch or world view transition.
- **SC-02 — O(1) bridge performance without Spoil Check**:
  - `SpoilCheckBridge.EnsureBound()` now returns in O(1) when `Status == NotInstalled` (after a single deferred check via `LongEventHandler.ExecuteWhenFinished` to preserve late initialization).
  - Cached the resolved `SpoilCheckAbiV1` type during `NotYetInitialized` (zero repeated `AppDomain` scans) and added `AssemblyScanCount` + `ProbeAbiTypeCompatibility` diagnostics.
- **SC-03 — Strict missed-opportunity letter eligibility**:
  - Separated non-visual prerequisites (`UnfoggedZone`, `ColonistInvolved`, `ColonyWitness`, `CustomPredicate`) from visual observation checks (`DirectObservation`, `Inspection`). Missed-opportunity letters now trigger only when the opportunity was genuinely discoverable and observation alone was missing.
- **SC-04 — Continuous default attentive observation + optional cumulative mode**:
  - `AttentiveAccumulatedSeconds` is now **continuous by default** (resets on zoom-out, panning away, map change, or fog), while still **suspending without resetting** whenever menus or world view obscure the scene.
  - Added backwards-compatible `<AttentiveCumulative>true|false</AttentiveCumulative>` manifest option and `ConfigureSecretAttentiveMode(secretId, bool cumulative)` (ABI v1.1).
- **SC-05 — Strengthened QA coverage**:
  - Added 21 dedicated consolidation assertions + 100,000-call bridge benchmarks (with and without Spoil Check) + incompatible major version (`Major = 2`) handshake probe + offscreen capture on a second active map (`Map_1`).

### v1.0.0 — Initial V1 Release (RimWorld 1.7 / Waylith)
- **ABI / API v1.0**:
  - Primitive-only cross-assembly `SpoilCheckAbiV1` + standalone `PublicBridge/SpoilCheckBridge.cs` with explicit `BridgeStatus`, deferred startup registration queue, version checks, and per-call/predicate fault isolation.
  - Registration for `Discovery`, `Exploit`, and `Interaction` secrets and per-profile secret options.
  - Full opportunity lifecycle: `NotifyInstant`, `OpenOpportunity`, `UpdateOpportunity`, `CloseOpportunity`, `CancelOpportunity`.
  - Reusable `ModSettings` UI helpers with individual anonymized rows and grouped reveal with exact deduplicated secret counts.
- **Shared Generator `SpoilCheckTextGen` v1.0.0** + `SpoilCheck.CodeGen.targets` (`schemaVersion="1"`).
- **V1 Gameplay Features**: Core-loot-only Universal Field Guide, isolated Local + single Global profiles with manual bidirectional copy and conflict preservation, real-time pause-compatible 5-level observation engine, 4-tier snark missed-opportunity letters, Waylith 960×540 + 320×180 offscreen shader-preserving photo capture, initial-occasion 16:9 manual viewfinder retake, ~4s Polaroid animation, and photo disk stats / open-folder button in mod settings.
