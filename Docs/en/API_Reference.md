# Public API Reference — Spoil Check (v1.1)

Spoil Check exposes two entry points:
1. **Zero-Reference Bridge (`SpoilCheck.Bridge.SpoilCheckBridge`)**: Recommended for virtually all mods. Compiles without referencing `SpoilCheck.dll`. Binds via reflection to `SpoilCheck.Api.SpoilCheckAbiV1` using exclusively BCL primitives and shared RimWorld/Unity types.
2. **Typed API (`SpoilCheck.Api.SpoilCheckApiV1`)**: Available for extensions that explicitly reference `SpoilCheck.dll`.

---

## 1. Bridge Lifecycle, Status & Fault Isolation

### `BridgeStatus` (`SpoilCheckBridge.Status`)
| Value | Meaning | Call Behavior |
|---|---|---|
| `NotYetBound` | Initial unbound state | Triggers `EnsureBound()` on first access |
| `Active` | Spoil Check v1.x loaded and bound | All API calls active |
| `NotInstalled` | `SpoilCheck` assembly not loaded | O(1) silent no-op (no repeated `AppDomain` assembly scans after the single deferred startup check); `GetEffective*` returns `localFallbackValue`; UI helpers render normal controls |
| `NotYetInitialized` | Assembly found before `SpoilCheckMod` finished startup | ABI type is cached (no repeated scans); `RegisterSecret`, `RegisterOption`, `ConfigureSecretAttentiveMode`, `RegisterPhotoVisualDrawer`, and `SubscribeEffectiveOptionsChanged` are queued and replayed automatically via `LongEventHandler.ExecuteWhenFinished` |
| `IncompatibleVersion` | ABI major ≠ `1` or minor too old | Logs a single warning and stays safely inactive |
| `Faulted` | Unexpected reflection binding failure | Logs warning and stays safely inactive without crashing your mod |

### Optional Load Ordering (`About/About.xml`)
- Add `<li>Laurient.SpoilCheck</li>` inside `<loadAfter>` in your `About/About.xml` (preserving all existing entries), and **never** add it to `<modDependencies>` or as a Steam Workshop required item. This guarantees Spoil Check loads before your mod whenever both are active, while raising zero missing-dependency warnings when Spoil Check is absent.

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
- `Systematic = 1 << 0` — Validates unconditionally upon trigger
- `UnfoggedZone = 1 << 1` — Focus cell must not be hidden by fog of war
- `ColonistInvolved = 1 << 2` — At least one player colonist is in `Subjects`
- `ColonyWitness = 1 << 3` — An awake, non-downed player colonist has line of sight within 22 cells
- `DirectObservation = 1 << 4` — Camera observes the subject according to `ObservationLevel`
- `Inspection = 1 << 5` — At least one entity in `Subjects` is selected in `Find.Selector`
- `CustomPredicate = 1 << 6` — Custom `Func<bool>` passed via `BridgeOpportunityContext.CustomPredicate`

### `BridgeConditionCombineMode`
- `AllOf = 0` — All selected flags must succeed
- `AnyOf = 1` — Any selected flag suffices (e.g., `ColonistInvolved | DirectObservation` with `AnyOf`)

### `BridgeObservationLevel`
- `Panoramic = 0` — Subject visible on the active map
- `Normal = 1` *(default)* — Zoom where characters are distinguishable (`CurrentZoom <= Middle` or `RootSize <= 24.5`)
- `Close = 2` — Close zoom (`CurrentZoom <= Close` or `RootSize <= 14.5`)
- `Attentive = 3` — Sustained **continuous by default** `Normal` observation for `AttentiveDurationSeconds` measured in real time (works while paused; **suspended without resetting** while menus or world view obscure the scene; resets to `0` if the player zooms out, pans away, switches maps, or fog obscures the cell). Source mods may opt into **cumulative** accumulation via `<AttentiveCumulative>true</AttentiveCumulative>` or `ConfigureSecretAttentiveMode(secretId, true)`.
- `Inspection = 4` — Voluntary selection of a subject entity

### `BridgeSecretState`
- `Hidden = 0`
- `HintObtained = 1`
- `Discovered = 2`
- `Spoiled = 3`
- `SpoiledAndEncountered = 4`

---

## 3. Exact Signatures of `SpoilCheckBridge`

### Registration & v1.1 Extensions
```csharp
bool RegisterSecret(BridgeSecretRegistration reg)
bool RegisterOption(BridgeOptionRegistration opt)
bool ConfigureSecretAttentiveMode(string secretId, bool cumulative)   // v1.1 (optional on v1.0)
void RegisterPhotoVisualDrawer(string modPackageId, Action<Map, CellRect> drawer) // v1.1 (optional on v1.0)
```
- **Returns (`RegisterSecret` / `RegisterOption` / `ConfigureSecretAttentiveMode`)**: `true` if registered/applied (or queued pending startup), `false` if Spoil Check is absent (`NotInstalled`), inactive, invalid, duplicate, or running on an older v1.0 ABI host without `ConfigureSecretAttentiveMode`.
- **Duplicates**: Duplicate `Id`s log a warning and are ignored without ever overwriting existing profile data.
- **`ConfigureSecretAttentiveMode`**: Configures `Attentive` timer behavior (`false` = continuous default, `true` = cumulative opt-in). Supports deferred startup queueing (replayed after `RegisterSecret`), absent Spoil Check, and v1.0 ABI compatibility. Can also be declared directly in the XML manifest via `<AttentiveCumulative>`.
- **`RegisterPhotoVisualDrawer`**: Returns `void` (safe no-op when Spoil Check is absent or on v1.0; queued when `NotYetInitialized`). Registers a **pure-visual** callback (`Action<Map, CellRect>`) invoked during Waylith photo capture for custom shaders/meshes drawn outside `Thing` / `Fleck` layers. Spoil Check **never** runs `MapComponentUpdate()` during photography to guarantee zero gameplay side effects; faulty drawers are isolated and auto-disabled after 3 exceptions.

### Observation & Opportunities
```csharp
bool NotifyInstant(string secretId, BridgeOpportunityContext ctx)
long OpenOpportunity(string secretId, BridgeOpportunityContext ctx)
void UpdateOpportunity(long handle, BridgeOpportunityContext ctx)
void CloseOpportunity(long handle)
void CancelOpportunity(long handle)
```
- **`NotifyInstant`**: Evaluates immediately and returns `true` if validated. Observable instant events that were missed (not fogged, not already known/spoiled, no other open opportunity) are considered for missed-opportunity letters. Auto-captured photos for instant events are immediately final.
- **`OpenOpportunity`**: Opens an identified observation window returning `handle > 0` (`0` if inactive/unavailable). Multiple concurrent handles for the same `secretId` are supported. Manual 16:9 photo retake remains available **only** while the initial discovery opportunity stays open.
- **`UpdateOpportunity`**: Updates live framing/subjects for an open handle without altering the fixed past event cell used for missed-opportunity letters.
- **`CloseOpportunity`**: Normal completion. A closed handle can never be validated retroactively. Evaluates missed-opportunity letters **only** when the opportunity was genuinely discoverable (all required non-visual prerequisites met, e.g. unfogged, `CustomPredicate` satisfied, witness present, **and for `Attentive` secrets: at least `AttentiveDurationSeconds` of unobstructed real time including while paused**), observation alone was missing, and **no other valid opportunity for the same `secretId` remains open**.
- **`CancelOpportunity`**: Clean cancellation (e.g., aborted event). **Never** sends a missed-opportunity letter and **never** revokes an already-acquired discovery.

### Effective Options & State Queries
```csharp
BridgeSecretState GetSecretState(string secretId)
bool IsOptionUnlocked(string optionId)
bool GetEffectiveBool(string optionId, bool modDefault, bool localFallbackValue)
int GetEffectiveInt(string optionId, int modDefault, int localFallbackValue)
float GetEffectiveFloat(string optionId, float modDefault, float localFallbackValue)
string GetEffectiveString(string optionId, string modDefault, string localFallbackValue)
void SubscribeEffectiveOptionsChanged(Action callback)
```
- While Spoil Check is active, any hidden option (where at least one required secret is neither `Discovered` nor `Spoiled` — a hint alone is insufficient) **always returns `modDefault`**. Without Spoil Check, `localFallbackValue` is returned.

### ModSettings UI Helpers
```csharp
void DrawModSecretOptionsHeader(Listing_Standard listing, string modPackageId)
void DrawBoolSecretOption(Listing_Standard listing, string optionId, string fallbackLabel, ref bool fallbackSettingValue, string fallbackTooltip = null)
void DrawFloatSecretOption(Listing_Standard listing, string optionId, string fallbackLabel, ref float fallbackSettingValue, float min, float max, string format = "0.#", string suffix = "")
void DrawIntSecretOption(Listing_Standard listing, string optionId, string fallbackLabel, ref int fallbackSettingValue, int min, int max, string suffix = "")
```
- Automatically render the active profile banner (Local Colony in-game / Global Profile at main menu), grouped reveal checkbox with exact deduplicated secret count, anonymized rows for locked options, and live editors when unlocked.
- For `string` options (read via `GetEffectiveString`), check `IsOptionUnlocked(optionId)` before rendering your custom text field in `DoSettingsWindowContents`.
- Without Spoil Check, fall back cleanly to vanilla RimWorld controls bound to `fallbackSettingValue`.
