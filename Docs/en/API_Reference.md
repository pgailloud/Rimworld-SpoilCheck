# Public API Reference — Spoil Check (v1.2)

Spoil Check (`packageId`: `Laurient.SpoilCheck`) exposes two entry points:
1. **Zero-Reference Bridge (`SpoilCheck.Bridge.SpoilCheckBridge`)**: Recommended for virtually all mods. Compiles without referencing `SpoilCheck.dll`. Binds via reflection to `SpoilCheck.Api.SpoilCheckAbiV1` using exclusively BCL primitives and shared RimWorld/Unity types.
2. **Typed API (`SpoilCheck.Api.SpoilCheckApiV1`)**: Available for extensions that explicitly reference `SpoilCheck.dll`.

---

## 1. Bridge Lifecycle, Status & Fault Isolation

### `BridgeStatus` (`SpoilCheckBridge.Status`)
| Value | Meaning | Call Behavior |
|---|---|---|
| `NotYetBound` | Initial unbound state | Triggers `EnsureBound()` on first access |
| `Active` | Spoil Check v1.x loaded and bound | All API calls supported by the loaded host are active |
| `NotInstalled` | `SpoilCheck` assembly not loaded | O(1) silent no-op (no repeated `AppDomain` assembly scans after the single deferred startup check); `GetEffective*` returns `localFallbackValue`; UI helpers render normal controls |
| `NotYetInitialized` | Assembly found before `SpoilCheckMod` finished startup | ABI type is cached; registration & subscription calls (`RegisterSecret`, `RegisterOption`, `ConfigureSecret*`, `ConfigureOptionMetadata`, `RegisterPhotoVisualDrawer`, `SubscribeEffectiveOptionsChanged`, `SubscribeBridgeReady`) are queued and replayed automatically via `LongEventHandler.ExecuteWhenFinished` |
| `IncompatibleVersion` | ABI major ≠ `1` or minor too old | Logs a single warning and stays safely inactive |
| `Faulted` | Unexpected reflection binding failure | Logs warning and stays safely inactive without crashing your mod |

### Optional Load Ordering (`About/About.xml`)
- Add `<li>Laurient.SpoilCheck</li>` inside `<loadAfter>` in your `About/About.xml` (preserving all existing entries), and **never** add it to `<modDependencies>` or as a Steam Workshop required item. This guarantees Spoil Check loads before your mod whenever both are active, while raising zero missing-dependency warnings when Spoil Check is absent.

### Safe Degradation on Older Hosts (v1.0 / v1.1)
- A v1.2 bridge runs cleanly against an older v1.0 or v1.1 Spoil Check host: all v1.0/v1.1 calls work normally, while optional v1.2 additions safely return `false` / `0` / empty array.
- **v1.2 restriction safety**: if a secret declares `AnyRequiredModPackageIds` or `PrerequisiteFlags != None` and the loaded host does not support ABI v1.2, the bridge **refuses to register that secret** (logs a clear warning and returns `false`) rather than silently dropping its restrictions. All other compatible secrets in the mod continue working normally.

### Third-Party Integration Compatibility Manager (v1.2)
- **Permanent ABI-major-independent endpoint (`SpoilCheck.Compat.SpoilCheckCompatEndpoint`)**: `SpoilCheckBridge.cs` (`BridgeVersion = "1.2.0"`) automatically reports its technical handshake status (compatible, v1.2 feature degradation, major/minor incompatibility, or binding fault) through a primitive-only static method completely decoupled from `SpoilCheckAbiV1` / future `SpoilCheckAbiV2`. Even an incompatible bridge can transmit its technical diagnostic safely.
- **Legacy bridge detection (v1.0 / v1.1)**: at startup, Spoil Check scans loaded mod assemblies for older `SpoilCheckBridge` classes (and direct `SpoilCheck.dll` references) that predate `SpoilCheckCompatEndpoint`. **An older bridge that remains supported (e.g., v1.0 / v1.1 on Spoil Check v1.2) is never flagged as incompatible.**
- **Documented limits of legacy detection**:
  1. Cannot detect a mod that renamed or obfuscated both `SpoilCheckBridge` and its `ExpectedAbiMajorVersion` / `MinAbiMinorVersion` fields, nor purely custom ad-hoc reflection without a `SpoilCheck` reference.
  2. A legacy bridge that has not yet been called at startup (`NotYetBound`) can have its declared version constants inspected, while runtime binding faults only become visible once invoked.
  3. Legacy v1.0 / v1.1 bridges do not use v1.2 features and therefore cannot report per-feature degradation.
- **Grouped player notification & privacy**: real incompatibilities produce a single grouped notice when the game UI becomes available (adapting the recommendation to *Update Spoil Check* vs *Contact mod author*), persist dismissed warnings per `(mod, version pair)` across sessions, and never fire when Spoil Check is absent or disabled. Neither the notification, the *Mod Compatibility* settings section, nor the clipboard diagnostic ever discloses any secret ID or secret content.

### Fault Isolation
- Every entry point in `SpoilCheckAbiV1` and `SpoilCheckBridge` is wrapped in isolated `try/catch` blocks.
- Any exception thrown by a mod-supplied `CustomPredicate` is logged once (`Log.ErrorOnce`) and auto-disabled on that opportunity after 3 faults so a defective mod can never disrupt Spoil Check or other compatible mods.

---

## 2. Bridge Enums & Data Types (`SpoilCheck.Bridge`)

### `BridgeSecretCategory` (fixed in V1)
- `Discovery = 0` — Hidden mechanic
- `Exploit = 1` — Secret reaction triggered by an exceptional situation
- `Interaction = 2` — Cross-mod secret involving 2+ mods (shown in *Interactions* collection and referenced in each participating mod)

### `BridgeObservationFlags` (`[Flags]`)
- `None = 0`
- `Systematic = 1 << 0` — Validates unconditionally upon trigger
- `UnfoggedZone = 1 << 1` — Focus cell must be valid and unfogged
- `ColonistInvolved = 1 << 2` — At least one player colonist is in `Subjects`
- `ColonyWitness = 1 << 3` — An awake, non-downed player colonist has line of sight within 22 cells
- `DirectObservation = 1 << 4` — Camera observes the subject according to `ObservationLevel`
- `Inspection = 1 << 5` — At least one entity in `Subjects` is selected in `Find.Selector`
- `CustomPredicate = 1 << 6` — Custom `Func<bool>` passed via `BridgeOpportunityContext.CustomPredicate`

### Semantics of `AllOf`, `AnyOf`, `UnfoggedZone`, `CustomPredicate`, and `PrerequisiteFlags`
- **Without `PrerequisiteFlags` (`PrerequisiteFlags == None`, unchanged v1.0/v1.1 behavior)**:
  - `AllOf`: **every** flag in `ObservationFlags` must be satisfied simultaneously.
  - `AnyOf`: **any** flag in `ObservationFlags` suffices. Note: in `AnyOf`, `UnfoggedZone` still gates `ColonyWitness`, `CustomPredicate`, `DirectObservation`, and missed-opportunity eligibility, but a true `CustomPredicate` validates directly without requiring `DirectObservation`.
- **With `PrerequisiteFlags` (v1.2, recommended for combining mandatory prerequisites AND alternative discovery triggers)**:
  - **Every** flag in `PrerequisiteFlags` (e.g., `UnfoggedZone | CustomPredicate`) is evaluated as a **mandatory AND gate** before `ObservationFlags`.
  - If any mandatory prerequisite fails, discovery cannot succeed, continuous `Attentive` progress resets, and no missed-opportunity letter can trigger.
  - Once all `PrerequisiteFlags` pass, `ObservationFlags` is evaluated according to `CombineMode` (`AllOf` or `AnyOf`, e.g., `ColonistInvolved | DirectObservation` with `AnyOf`).

### Mod Dependencies: `RequiredModPackageIds` (AND) and `AnyRequiredModPackageIds` (OR, v1.2)
- `RequiredModPackageIds`: **all** listed mods must be active (`AND`).
- `AnyRequiredModPackageIds` *(v1.2)*: if non-empty, **at least one** listed mod must be active (`OR`).
- For `Category == Interaction`: all `RelatedModPackageIds` must be active **except** those also listed inside `AnyRequiredModPackageIds` (which are evaluated with `OR` logic among themselves).
- Unavailable secrets are excluded from progression while preserving all saved profile history if dependencies return later.

### `BridgeObservationLevel`
- `Panoramic = 0` — Subject visible on the active map
- `Normal = 1` *(default)* — Zoom where characters are distinguishable (`CurrentZoom <= Middle` or `RootSize <= 24.5`)
- `Close = 2` — Close zoom (`CurrentZoom <= Close` or `RootSize <= 14.5`)
- `Attentive = 3` — Sustained **continuous by default** `Normal` observation for `AttentiveDurationSeconds` in real time (works while paused; **suspended without resetting** while menus or world view obscure the scene; resets to `0` on zoom-out, pan-away, map switch, or fog). Source mods may opt into **cumulative** mode via `<AttentiveCumulative>true</AttentiveCumulative>` or `ConfigureSecretAttentiveMode(secretId, true)`.
- `Inspection = 4` — Voluntary selection of a subject entity

### `BridgeFloatDisplayMode`, `BridgeFloatOptionFormat` & `BridgeIntOptionFormat` *(v1.2)*
- `BridgeFloatDisplayMode`:
  - `Raw = 0` — Raw numeric value + optional suffix
  - `PercentRatio = 1` — RimWorld ratio (`0.15f` displayed as `15%` EN / `15 %` FR)
  - `PercentDirect = 2` — Direct percentage points (`15f` displayed as `15%` EN / `15 %` FR)
  - `Multiplier = 3` — Multiplier (`1.5f` displayed as `1.5x` EN / `1,5 ×` FR)
- `struct BridgeFloatOptionFormat` (`Step`, `DisplayMode`, `Format`, `Suffix`, `FallbackTooltip`) and `struct BridgeIntOptionFormat` (`Step`, `Suffix`, `FallbackTooltip`): value types used by the v1.2 `DrawFloatSecretOption` / `DrawIntSecretOption` overloads to guarantee **zero `CS0121` overload ambiguity** with v1.0/v1.1 call sites.

### `BridgeSecretState`
- `Hidden = 0`, `HintObtained = 1`, `Discovered = 2`, `Spoiled = 3`, `SpoiledAndEncountered = 4`.

---

## 3. Exact Signatures of `SpoilCheckBridge`

### Registration, Lifecycle & v1.1 / v1.2 Extensions
```csharp
string BridgeVersion { get; }   // const "1.2.0"
BridgeStatus Status { get; }
bool IsActive { get; }
int AssemblyScanCount { get; }
void EnsureBound()
BridgeStatus ProbeAbiTypeCompatibility(Type abiType, out string diagnostic)
void SubscribeBridgeReady(Action callback)                                                     // v1.2

bool RegisterSecret(BridgeSecretRegistration reg)
bool RegisterOption(BridgeOptionRegistration opt)
bool ConfigureSecretAttentiveMode(string secretId, bool cumulative)                            // v1.1
void RegisterPhotoVisualDrawer(string modPackageId, Action<Map, CellRect> drawer)              // v1.1
bool ConfigureSecretAnyRequiredMods(string secretId, string[] anyRequiredModPackageIds)        // v1.2
bool ConfigureSecretPrerequisites(string secretId, BridgeObservationFlags prerequisiteFlags)   // v1.2
bool ConfigureOptionMetadata(string optionId, bool hasRange, float min, float max, float step = 0f, BridgeFloatDisplayMode displayMode = BridgeFloatDisplayMode.Raw) // v1.2
```
- **`SubscribeBridgeReady`**: invokes `callback` immediately if the bridge is already `Active`, or once right after deferred startup binding finishes (after queued registrations flush). Never fires if Spoil Check is absent or incompatible.
- **`RegisterPhotoVisualDrawer`**: returns `void` (safe no-op when Spoil Check is absent or on v1.0). Always use the callback's `map` parameter (never `Find.CurrentMap`) to support multi-map offscreen captures.

### Observation, Opportunities & Diagnostics
```csharp
bool NotifyInstant(string secretId, BridgeOpportunityContext ctx)
long OpenOpportunity(string secretId, BridgeOpportunityContext ctx)
void UpdateOpportunity(long handle, BridgeOpportunityContext ctx)
void CloseOpportunity(long handle)
void CancelOpportunity(long handle)
int GetActiveOpportunityCount(string modPackageId = null)                                      // v1.2
string[] GetActiveOpportunitySecretIds(string modPackageId = null)                             // v1.2
```
- **`CloseOpportunity`**: normal completion. Evaluates missed-opportunity letters **only** when the opportunity was genuinely discoverable (`PrerequisiteFlags` + non-visual prerequisites met, **and for `Attentive` secrets: at least `AttentiveDurationSeconds` of unobstructed real time including while paused**), observation alone was missing, and no other valid opportunity for the same `secretId` remains open.
- **`CancelOpportunity`**: clean cancellation. Never triggers a missed-opportunity letter and never revokes an acquired discovery.
- **`GetActiveOpportunityCount` / `GetActiveOpportunitySecretIds`**: public diagnostics to detect forgotten open observation windows (returns `0` / empty array when Spoil Check is absent or on v1.0/v1.1).

### Effective Values, Unlocked Setters, Resets & Voluntary Migration
```csharp
BridgeSecretState GetSecretState(string secretId)
bool IsOptionUnlocked(string optionId)
bool GetEffectiveBool(string optionId, bool modDefault, bool localFallbackValue)
int GetEffectiveInt(string optionId, int modDefault, int localFallbackValue)
float GetEffectiveFloat(string optionId, float modDefault, float localFallbackValue)
string GetEffectiveString(string optionId, string modDefault, string localFallbackValue)
void SubscribeEffectiveOptionsChanged(Action callback)

// v1.2 extensions: presets, bounds, resets & voluntary standalone migration
bool SetUnlockedBool(string optionId, bool value)
bool SetUnlockedInt(string optionId, int value)
bool SetUnlockedFloat(string optionId, float value)
bool SetUnlockedString(string optionId, string value)
bool ResetUnlockedOption(string optionId)
int ResetUnlockedOptionsForMod(string modPackageId)
void ReportStandaloneOptionValue(string optionId, string serializedStandaloneValue)
bool TryImportStandaloneOption(string optionId, string serializedStandaloneValue = null)
int ImportUnlockedStandaloneOptionsForMod(string modPackageId)
```
- **Locked option safety**: `GetEffective*` strictly returns `modDefault` while locked. `SetUnlocked*`, `ResetUnlocked*`, and `TryImportStandaloneOption` re-validate the live active profile, unlocked state, declared `ValueType`, finite float (`NaN`/`Infinity` rejected), declared `[MinValue, MaxValue]` bounds, and `Step`, returning `false` without mutating locked options.
- **`ResetUnlockedOptionsForMod`**: resets all **already-unlocked** secret options of `modPackageId` to mod defaults in the active profile only (returns the number of unlocked options processed; never touches locked options, other profiles, or standalone settings).

### ModSettings UI Helpers
```csharp
void DrawModSecretOptionsHeader(Listing_Standard listing, string modPackageId)
void DrawBoolSecretOption(Listing_Standard listing, string optionId, string fallbackLabel, ref bool fallbackSettingValue, string fallbackTooltip = null)

// v1.0 signatures (preserved intact)
void DrawFloatSecretOption(Listing_Standard listing, string optionId, string fallbackLabel, ref float fallbackSettingValue, float min, float max, string format = "0.#", string suffix = "")
void DrawIntSecretOption(Listing_Standard listing, string optionId, string fallbackLabel, ref int fallbackSettingValue, int min, int max, string suffix = "")

// v1.2 unambiguous struct overloads: step, 4 float display modes, standalone tooltips & voluntary import
void DrawFloatSecretOption(Listing_Standard listing, string optionId, string fallbackLabel, ref float fallbackSettingValue, float min, float max, BridgeFloatOptionFormat options)
void DrawIntSecretOption(Listing_Standard listing, string optionId, string fallbackLabel, ref int fallbackSettingValue, int min, int max, BridgeIntOptionFormat options)
```
- Automatically render the active profile banner (Local Colony in-game / Global Profile at main menu), a **sober non-revealing notice** when locked options have customized standalone values held at default, a discreet **per-option voluntary import button** for unlocked options (plus a **grouped confirmation button** in the header when ≥ 2 unlocked options are importable), grouped reveal with exact deduplicated secret counts, and anonymized rows for locked options.
- Without Spoil Check, render standalone controls with localized formatting, configurable step snapping, and `FallbackTooltip`.
