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

### v1.0.2 — Alignement pont public / documentation & durée minimale attentive (SC-06 à SC-08, T9)
- **SC-06 (`SpoilCheckBridge.ConfigureSecretAttentiveMode`)** : exposition directe de `bool ConfigureSecretAttentiveMode(string secretId, bool cumulative)` sur le pont public sans référence DLL, avec file d'initialisation différée (rejouée après `RegisterSecret`), retour sûr `false` en l'absence de Spoil Check et compatibilité ABI v1.0.
- **SC-07 (`RegisterPhotoVisualDrawer`)** : harmonisation des documentations FR et EN sur la signature réelle `void RegisterPhotoVisualDrawer(string modPackageId, Action<Map, CellRect> drawer)`.
- **SC-08 (Durée minimale d'une occasion `Attentive`)** : une occasion nécessitant une observation attentive prolongée n'émet une lettre d'occasion manquée que si le joueur a effectivement disposé d'au moins `AttentiveDurationSeconds` de temps réel non masqué par un menu (y compris en pause) avec tous les prérequis non visuels satisfaits.
- **T9 (`Tests/PublicBridgeDocConformance`)** : ajout d'un projet de test de compilation dédié consommant exclusivement `PublicBridge/SpoilCheckBridge.cs` (`TreatWarningsAsErrors=true`, zéro référence à `SpoilCheck.dll`) qui verrouille toutes les signatures publiques documentées v1.0 et v1.1.

### v1.0.1 — Consolidation technique (ABI / API v1.1, rétrocompatible v1.0)
- **SC-01 — Capture photo sans effets de bord & garde anti-récursion** :
  - Suppression complète de l'appel à `MapComponentUpdate()` dans `WaylithPhotoCapture.RenderMapSceneForPhoto`.
  - Ajout du registre opt-in purement visuel `RegisterPhotoVisualDrawer(modPackageId, Action<Map, CellRect>)` (ABI v1.1, optionnel côté pont v1.0, auto-désactivé après 3 exceptions).
  - Ajout d'une garde anti-récursion stricte (`PhotoCaptureScope.IsCapturing`), respect strict de `EnablePhotoCapture = false` (capture auto + viseur manuel) et fermeture automatique propre du viseur 16:9 lors d'un changement de carte ou passage en vue monde.
- **SC-02 — Performance O(1) du pont en l'absence de Spoil Check** :
  - `SpoilCheckBridge.EnsureBound()` retourne immédiatement en O(1) lorsque `Status == NotInstalled` (après une unique vérification différée via `LongEventHandler.ExecuteWhenFinished` pour préserver les initialisations tardives).
  - Mise en cache du type `SpoilCheckAbiV1` lorsque `Status == NotYetInitialized` (zéro rescan d'assemblies) et ajout des diagnostics `AssemblyScanCount` et `ProbeAbiTypeCompatibility`.
- **SC-03 — Éligibilité stricte aux lettres d'occasion manquée** :
  - Séparation explicite des prérequis non visuels (`UnfoggedZone`, `ColonistInvolved`, `ColonyWitness`, `CustomPredicate`) et des conditions d'observation (`DirectObservation`, `Inspection`). Une lettre d'occasion manquée n'est émise que si l'occasion a été réellement découvrable et que seule l'observation a fait défaut.
- **SC-04 — Observation attentive continue par défaut + mode cumulatif optionnel** :
  - `AttentiveAccumulatedSeconds` est désormais **continu par défaut** (remis à zéro en cas de dézoom, déplacement hors champ, changement de carte ou brouillard), tout en restant **suspendu sans remise à zéro** lorsqu'un menu ou la carte du monde masque la scène.
  - Ajout rétrocompatible de `<AttentiveCumulative>true|false</AttentiveCumulative>` dans le manifeste XML et de `ConfigureSecretAttentiveMode(secretId, bool cumulative)` (ABI v1.1).
- **SC-05 — Campagne de tests renforcée** :
  - Ajout de 21 assertions de consolidation dédiées + benchmark 100 000 appels (avec et sans Spoil Check) + sonde de version majeure incompatible (`Major = 2`) + capture hors écran sur une deuxième carte active (`Map_1`).

### v1.0.0 — Sortie initiale V1 (RimWorld 1.7 / Waylith)
- **ABI / API v1.0** :
  - `SpoilCheckAbiV1` (signatures exclusivement primitives BCL + types RimWorld/Unity communs, sans référence DLL obligatoire).
  - `PublicBridge/SpoilCheckBridge.cs` avec gestion explicite des états (`Active`, `NotInstalled`, `NotYetInitialized`, `IncompatibleVersion`, `Faulted`), file d'attente d'initialisation différée et isolation des exceptions.
  - Enregistrement de secrets (`Discovery`, `Exploit`, `Interaction`) et d'options secrètes par profil.
  - Cycle d'opportunités complet : `NotifyInstant`, `OpenOpportunity`, `UpdateOpportunity`, `CloseOpportunity`, `CancelOpportunity`.
  - Helpers `ModSettings` réutilisables avec révélation individuelle anonymisée et groupée sans doublons.
- **Générateur commun `SpoilCheckTextGen` v1.0.0** + `SpoilCheck.CodeGen.targets` (`schemaVersion="1"`).
- **Fonctionnalités V1** : Guide universel (butin Core uniquement), profil local + profil global unique avec copie bidirectionnelle manuelle, moteur d'observation temps réel en pause (5 niveaux, suspension menus), lettres d'occasions manquées (4 niveaux de sournoiserie), capture photo Waylith 960×540 + 320×180 (hors écran, en pause, shaders préservés), viseur manuel 16:9 limité à l'occasion initiale, animation Polaroid ~4 s et statistiques/ouverture du dossier photos dans les options.
