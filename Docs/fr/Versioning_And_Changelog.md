# Historique des versions de l'API & règles de compatibilité

---

## Règles de compatibilité (SemVer ABI)

Spoil Check expose deux constantes de version dans `SpoilCheckAbiV1` et `SpoilCheckApiV1` :
- **`ApiMajorVersion`** : incrémenté uniquement en cas de rupture binaire ou sémantique de l'ABI. Un pont `SpoilCheckBridge.cs` compilé pour `Major == 1` refusera proprement une future `Major == 2` (`BridgeStatus.IncompatibleVersion`) sans faire planter le mod consommateur.
- **`ApiMinorVersion`** : incrémenté lors d'ajouts rétrocompatibles (nouvelles méthodes ou nouveaux drapeaux optionnels). Toutes les méthodes existantes d'une même version majeure conservent exactement leurs signatures primitives et leur sémantique.

### Schéma du manifeste (`schemaVersion`)
- `SpoilCheckTextGen` vérifie explicitement l'attribut `schemaVersion` du manifeste XML.
- La V1 supporte `schemaVersion="1"`. Toute évolution cassante introduira `schemaVersion="2"` tout en documentant la migration.

---

## Historique des versions

### v1.0.0 — Sortie initiale V1 (RimWorld 1.7 / Waylith)
- **ABI / API v1.0** :
  - `SpoilCheckAbiV1` (signatures exclusivement primitives BCL + types RimWorld/Unity communs, sans référence DLL obligatoire).
  - `PublicBridge/SpoilCheckBridge.cs` avec gestion explicite des états (`Active`, `NotInstalled`, `NotYetInitialized`, `IncompatibleVersion`, `Faulted`), file d'attente d'initialisation différée et isolation des exceptions.
  - Enregistrement de secrets (`Discovery`, `Exploit`, `Interaction`) et d'options secrètes par profil.
  - Cycle d'opportunités complet : `NotifyInstant`, `OpenOpportunity`, `UpdateOpportunity`, `CloseOpportunity`, `CancelOpportunity`.
  - Helpers `ModSettings` réutilisables avec révélation individuelle anonymisée et groupée sans doublons.
- **Générateur commun `SpoilCheckTextGen` v1.0.0** + `SpoilCheck.CodeGen.targets` (`schemaVersion="1"`).
- **Fonctionnalités V1** : Guide universel (butin Core uniquement), profil local + profil global unique avec copie bidirectionnelle manuelle, moteur d'observation temps réel en pause (5 niveaux, suspension menus), lettres d'occasions manquées (4 niveaux de sournoiserie), capture photo Waylith 960×540 + 320×180 (hors écran, en pause, shaders préservés), viseur manuel 16:9 limité à l'occasion initiale, animation Polaroid ~4 s et statistiques/ouverture du dossier photos dans les options.
