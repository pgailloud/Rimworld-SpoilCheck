# Spoil Check (RimWorld 1.7 / Waylith)

**Spoil Check** (`v1.1.2` — API `v1.2`) is an optional cross-mod discovery framework for **RimWorld 1.7** (Core + Harmony, no DLC required). It lets compatible mods make their hidden surprises browsable in-game while preserving the joy of natural discovery, isolating secret mod options per colony profile, and immortalizing first discoveries with a Polaroid photograph.

> **Framework notice:** Spoil Check only displays secrets for mods that integrate it. It does not automatically generate secrets for unrelated mods. Compatible mods continue working normally without Spoil Check installed.

---

## Installation (Players)

1. Subscribe to **Harmony** (`brrainz.harmony`) and **Spoil Check** (`Laurient.SpoilCheck`) on the Steam Workshop — or extract `SpoilCheck/` from the release archive into your RimWorld `Mods/` folder.
2. Load order:
   - `Harmony` (`brrainz.harmony`)
   - `Core` (`Ludeon.RimWorld`)
   - `Spoil Check` (`Laurient.SpoilCheck`)
   - Any compatible mods declaring `<loadAfter><li>Laurient.SpoilCheck</li></loadAfter>`
3. No DLC, GABS, or RimBridgeServer is required. RimWorld's auto-sort handles load order automatically.

---

## Documentation (FR & EN)

### Français (`Docs/fr/`)
- [Guide de démarrage rapide](Docs/fr/QuickStart.md)
- [Référence complète de l'API publique (v1.2)](Docs/fr/API_Reference.md)
- [Manifeste XML, validations et générateur commun](Docs/fr/Manifest_And_Generator.md)
- [Intégration avancée & migration d'un mod 01/02/03](Docs/fr/Advanced_And_Migration.md)
- [Protocole de test anti-spoiler pour agents IA (GABS)](Docs/fr/Agent_Testing_Protocol.md)
- [Historique des versions de l'API & compatibilité](Docs/fr/Versioning_And_Changelog.md)

### English (`Docs/en/`)
- [Quick Start Guide](Docs/en/QuickStart.md)
- [Public API Reference (v1.2)](Docs/en/API_Reference.md)
- [XML Manifest, Validation & Shared Generator](Docs/en/Manifest_And_Generator.md)
- [Advanced Integration & 01/02/03 Migration Guide](Docs/en/Advanced_And_Migration.md)
- [Anti-Spoiler Testing Protocol for AI Agents (GABS)](Docs/en/Agent_Testing_Protocol.md)
- [API Versioning & Changelog](Docs/en/Versioning_And_Changelog.md)

---

## For Modders / Pour les moddeurs

- **Standalone zero-reference public bridge:** [`PublicBridge/SpoilCheckBridge.cs`](PublicBridge/SpoilCheckBridge.cs) (copy into your mod; never reference `SpoilCheck.dll`)
- **Optional dependency declaration (`About/About.xml`):** add `<li>Laurient.SpoilCheck</li>` to `<loadAfter>` only — never to `<modDependencies>` and never as a Required Item on Steam Workshop.
- **Optional GABS / RimBridgeServer companion:** `1.7/BridgeTools/SpoilCheck.BridgeTools.dll` (anti-spoiler automated testing modes for AI agents; zero dependency inside `SpoilCheck.dll`).
- **Developer tools, examples, demo mods & QA suite (public source repository only, excluded from player distribution):**
  - `Tools/SpoilCheckTextGen/` — shared XML manifest validator & code/localization/Markdown generator (MSBuild + CLI)
  - `Examples/MinimalIntegration/` — minimal compilable zero-reference integration example
  - `DemoMods/` — `SpoilCheckDemoAlpha`, `SpoilCheckDemoBeta`, `SpoilCheckDemoSynergy` (fictional standalone demo mods)
  - `Tests/PublicBridgeDocConformance/` — compile-time conformance test (`T9`) locking all v1.0 / v1.1 / v1.2 signatures without `CS0121`
  - `TEST_RESULTS.md` — full in-game and compile-time validation log

---

## Known Limitations (V1.1.2)

- **Mid-save installation:** Spoil Check cannot retroactively validate secret events that happened before it was installed; only events occurring while Spoil Check is active (or explicitly re-checked by a compatible mod) are recorded.
- **Uninstalling mid-save:** if you disable Spoil Check and re-save a colony, RimWorld drops Spoil Check's local `GameComponent` data from that save file (your Global Profile and saved photographs on disk remain intact).
- **One global profile & manual copy only:** V1 provides one Local Profile per colony and one Global Profile with manual bidirectional copy (no automatic cloud sync, multiple global profiles, favorite-photo overrides, or decorative photo frames in V1).
- **No automatic deletion of orphaned photos:** photographs are stored outside save files and never auto-deleted in V1; use the *Open photographs folder* button in Mod Settings if you wish to clean up manually.
- **Automated testing isolation:** `SecretTesting` isolates Spoil Check profiles and temporary photos, but cannot roll back RimWorld gameplay state changes (colony pawns, consumed guides, or world changes) — always use dedicated test saves.

---

## License & Attributions

Released under the [MIT License](LICENSE) (`Copyright (c) 2026 Laurient`).

- **Harmony** (`brrainz.harmony`) by Andreas Pardeike — required runtime dependency for RimWorld patching.
- **RimBridgeServer / GABS** — optional developer/QA integration (`SpoilCheck.BridgeTools.dll`), never required to play.
