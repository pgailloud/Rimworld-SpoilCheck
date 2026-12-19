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

### v1.0.0 — Initial V1 Release (RimWorld 1.7 / Waylith)
- **ABI / API v1.0**:
  - Primitive-only cross-assembly `SpoilCheckAbiV1` + standalone `PublicBridge/SpoilCheckBridge.cs` with explicit `BridgeStatus`, deferred startup registration queue, version checks, and per-call/predicate fault isolation.
  - Registration for `Discovery`, `Exploit`, and `Interaction` secrets and per-profile secret options.
  - Full opportunity lifecycle: `NotifyInstant`, `OpenOpportunity`, `UpdateOpportunity`, `CloseOpportunity`, `CancelOpportunity`.
  - Reusable `ModSettings` UI helpers with individual anonymized rows and grouped reveal with exact deduplicated secret counts.
- **Shared Generator `SpoilCheckTextGen` v1.0.0** + `SpoilCheck.CodeGen.targets` (`schemaVersion="1"`).
- **V1 Gameplay Features**: Core-loot-only Universal Field Guide, isolated Local + single Global profiles with manual bidirectional copy and conflict preservation, real-time pause-compatible 5-level observation engine, 4-tier snark missed-opportunity letters, Waylith 960×540 + 320×180 offscreen shader-preserving photo capture, initial-occasion 16:9 manual viewfinder retake, ~4s Polaroid animation, and photo disk stats / open-folder button in mod settings.
