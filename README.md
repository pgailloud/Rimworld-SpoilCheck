# Spoil Check (RimWorld 1.7 / Waylith)

**Spoil Check** est un mod facultatif et un framework ouvert pour RimWorld 1.7 (Core + Harmony, aucun DLC requis). Il rend les surprises des mods compatibles consultables en jeu, préserve le plaisir de la découverte naturelle, encadre les options secrètes par profil et immortalise la première découverte par une photographie Polaroid.

---

## Documentation / Documentation (FR & EN)

### Français (`Docs/fr/`)
- [Guide de démarrage rapide](Docs/fr/QuickStart.md)
- [Référence complète de l'API publique (v1)](Docs/fr/API_Reference.md)
- [Manifeste XML, validations et générateur commun](Docs/fr/Manifest_And_Generator.md)
- [Intégration avancée & migration d'un mod 01/02/03](Docs/fr/Advanced_And_Migration.md)
- [Protocole de test anti-spoiler pour agents IA (GABS)](Docs/fr/Agent_Testing_Protocol.md)
- [Historique des versions de l'API & compatibilité](Docs/fr/Versioning_And_Changelog.md)

### English (`Docs/en/`)
- [Quick Start Guide](Docs/en/QuickStart.md)
- [Public API Reference (v1)](Docs/en/API_Reference.md)
- [XML Manifest, Validation & Shared Generator](Docs/en/Manifest_And_Generator.md)
- [Advanced Integration & 01/02/03 Migration Guide](Docs/en/Advanced_And_Migration.md)
- [Anti-Spoiler Testing Protocol for AI Agents (GABS)](Docs/en/Agent_Testing_Protocol.md)
- [API Versioning & Changelog](Docs/en/Versioning_And_Changelog.md)

---

## Outils, exemples et mods de démonstration

- **Pont public sans référence DLL** : `PublicBridge/SpoilCheckBridge.cs`
- **Générateur commun versionné (MSBuild + CLI)** : `Tools/SpoilCheckTextGen/`
- **Exemple minimal compilable (sans `SpoilCheck.dll`)** : `Examples/MinimalIntegration/`
- **Mods de démonstration fictifs séparés et désactivables** :
  - `DemoMods/SpoilCheckDemoAlpha/` (mod témoin A : découvertes, exploit, options secrètes 1-secret et 2-secrets, scène observable + shader Waylith)
  - `DemoMods/SpoilCheckDemoBeta/` (mod témoin B)
  - `DemoMods/SpoilCheckDemoSynergy/` (mod tiers déclarant une interaction entre Alpha et Beta)
- **Test de conformité compile-time du pont public (T9)** : `Tests/PublicBridgeDocConformance/` (compile exclusivement `PublicBridge/SpoilCheckBridge.cs` sans référence à `SpoilCheck.dll` et verrouille toutes les signatures documentées v1.0 / v1.1 / v1.2 sans ambiguïté `CS0121`)
- **Compagnon facultatif GABS / RimBridgeServer** : `Source/SpoilCheck.BridgeTools/` → `1.7/BridgeTools/SpoilCheck.BridgeTools.dll` (mode de test anti-spoiler pour agents IA, zéro dépendance dans `SpoilCheck.dll`)
- **Résultats des tests en jeu** : [TEST_RESULTS.md](TEST_RESULTS.md)
