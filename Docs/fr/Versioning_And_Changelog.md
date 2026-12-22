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

### v1.1.2 — Stabilisation pour la première publication publique (API / ABI v1.2)
- **Filtre anti-spoiler « Découvert » par défaut et réinitialisation de contexte** : l'interface principale s'ouvre désormais sur le filtre existant **Découvert** (`SecretDisplayState.Discovered`), masque les catégories vides, les mods sans découverte et les dénominateurs `/total` cachés hors filtres *Tous les états* / *Caché*, et réinitialise intégralement filtres, recherche, sélections et positions de défilement avant tout rendu lors d'un changement de contexte (Local ↔ Global, nouvelle partie, chargement d'une sauvegarde, retour au menu principal ou transition de session de test), tout en conservant le filtre volontaire lors d'une fermeture/réouverture d'onglet dans un même contexte.
- **Ouverture ciblée depuis une lettre sans fuite** : l'ouverture d'une fiche depuis une lettre *Spoiled ! et rencontré* bascule strictement sur le filtre d'état correspondant au secret ciblé plutôt que sur *Tous les états*.
- **Garde `Current.Game != null` dans `SpoilCheckTestSessionManager`** : empêche une `NullReferenceException` sur `Find.LetterStack` lors de la clôture d'une session de test sur l'écran titre (`Entry`).
- **Séparation joueur / développeur, hygiène binaire et identité visuelle** : builds `Release` déterministes sans chemin `.pdb` absolu (`DebugType=none`, `DebugSymbols=false`, `PathMap`), ajout de la licence MIT (`LICENSE`), finalisation de `About/Preview.png` et `About/ModIcon.png`, exclusion du runner QA de la build `Release` via `#if SPOILCHECK_QA`, distribution joueur allégée à 20 fichiers d'exécution avec README joueur bilingue dédié (`Docs/Distribution/README_Player.md` copié en `README.md`, `Source/`/`PublicBridge/`/`Docs/` distribués séparément sur GitHub), script `Tools/BuildReleasePackage.ps1` générant et vérifiant post-ZIP `SpoilCheck-1.1.2.zip` et `SpoilCheck-DemoMods-1.1.2.zip` (intégrité, égalité SHA-256 fichier par fichier, audit binaire ASCII/UTF-16, XML et liens), et guides bilingues [DemoMods.md](DemoMods.md).
- **Rétrocompatibilité complète** : l'API/ABI reste strictement en **v1.2**, compatible avec tous les ponts v1.0 / v1.1 / v1.2 et le compagnon facultatif `SpoilCheck.BridgeTools.dll`.

### v1.1.1 — Mode de test anti-spoiler pour agents IA (GABS / RimBridgeServer)
- **Modes `Normal`, `TechnicalTesting` et `SecretTesting`** : moteur 100 % en mémoire (`SpoilCheckTestSessionManager`), jamais activé par la seule présence ou connexion de GABS ; `TechnicalTesting` par défaut pour les sessions explicitement déclarées comme automatisées.
- **Avertissement in-game `SPOILER ALERT` (5 s ou 10 s temps réel)** : message simplifié (*« Des secrets vont être révélés. Détournez le regard ! »* / *"Secrets are about to be revealed. Look away now!"*), section « Tests automatisés » dans les options de Spoil Check (*Afficher les avertissements anti-spoiler* activé par défaut + durée configurable **5 s** par défaut ou **10 s**, masquée si désactivé), paramètre facultatif `showSpoilerAlert` (distinct de `waitForAlert`) sur `begin_test_session` et `set_test_mode`, fonctionne en jeu (y compris en pause) et au menu principal, strictement non révélateur, affiché une seule fois par séquence continue de `SecretTesting` et réarmé à chaque nouvelle séquence distincte.
- **Isolation & anti-contamination** : profils local et global éphémères en mémoire, dossier photos temporaire `Photos/_TestSession_<id>/` purgé automatiquement à la sortie et au redémarrage après crash, jetons de contexte sur les opportunités / notifications différées / Polaroids empêchant toute contamination des profils réels après clôture, et marquage `isFromTestSession` des lettres de test avec purge au rechargement en mode `Normal`.
- **Compagnon facultatif GABS** (`1.7/BridgeTools/SpoilCheck.BridgeTools.dll`, zéro dépendance dans `SpoilCheck.dll`) : outils `spoilcheck/begin_test_session`, `spoilcheck/set_test_mode`, `spoilcheck/heartbeat_test_session`, `spoilcheck/end_test_session`, `spoilcheck/get_test_session_status` + `DebugActions` de secours, et triple filet de récupération (état RAM + surveillance déconnexion GABP avec grâce 3 s + bail TTL + bouton discret en jeu).
- **Rétrocompatibilité totale** : aucune modification d'ABI ni des ponts `SpoilCheckBridge.cs` v1.0 / v1.1 / v1.2. Voir [Protocole de test anti-spoiler pour agents IA](Agent_Testing_Protocol.md).

### v1.1.0 — Mise à jour V1.1 (ABI / API v1.2, rétrocompatible v1.0 / v1.1)
- **Volet A — Fréquence d'apparition des Guides universels (`0–500 %`, défaut `100 %`)** :
  - Ajout du réglage global non cumulatif basé sur des baselines immuables (`UniversalGuideLootController`), ne ciblant strictement que les entrées de butin produisant exclusivement `SpoilCheck_UniversalGuide` (avec déduplication par référence, effectif immédiatement sans redémarrer la partie).
  - Hauteur dynamique de la fenêtre de paramètres de Spoil Check + traductions EN/FR complètes + standardisation `Laurient.SpoilCheck`.
- **Volet B — Options secrètes v1.2, préréglages, formatage & migration volontaire** :
  - Ajout de `ConfigureOptionMetadata`, `SetUnlockedBool/Int/Float/String`, `ResetUnlockedOption`, `ResetUnlockedOptionsForMod`, `ReportStandaloneOptionValue`, `TryImportStandaloneOption`, `ImportUnlockedStandaloneOptionsForMod`.
  - Ajout de `BridgeFloatDisplayMode` (`Raw`, `PercentRatio`, `PercentDirect`, `Multiplier`) et des surcharges `struct` sans ambiguïté `CS0121` (`BridgeFloatOptionFormat`, `BridgeIntOptionFormat`) avec pas configurable, formatage/ponctuation localisés EN/FR, infobulles en mode autonome, avis sobre pour options verrouillées personnalisées et import volontaire (par option + groupé avec revalidation à la confirmation).
- **Volet C — Conditions de découverte, dépendances & diagnostics** :
  - Ajout de `<AnyRequiredMods>` (OU logique, combiné à `<RequiredMods>` et géré proprement avec `Interaction`) et `<PrerequisiteFlags>` (ET obligatoire explicite avant `ObservationFlags`), avec dégradation sûre sur anciens hôtes v1.0/v1.1 (refus documenté plutôt qu'enregistrement sans restrictions).
  - Ajout de `SubscribeBridgeReady`, `GetActiveOpportunityCount` et `GetActiveOpportunitySecretIds`.
- **Volet D — `SpoilCheckTextGen` v1.1.0** :
  - Cases à cocher préservées par identifiant stable dans `01-DECOUVERTE.md`, sections repliables `<details>` dans `02`/`03`, statistiques agrégées, `<Metadata>` et `<DevNotes>` (strictement exclus du jeu), respect strict des 3 niveaux de confidentialité, et compilation communautaire sans clone local (`<SpoilCheckSkipCodeGen>`).
- **Volet G — Gestionnaire de compatibilité des intégrations tierces** :
  - Endpoint permanent indépendant de la version majeure ABI (`SpoilCheck.Compat.SpoilCheckCompatEndpoint`), scanner de détection des anciens ponts v1.0/v1.1 (jamais marqués incompatibles tant que supportés, limites documentées), notification regroupée persistante par `(mod, versions)` avec recommandation adaptée (*Mettre à jour Spoil Check* vs *Contacter l'auteur du mod*), section « Compatibilité des mods » dans les paramètres avec copie du diagnostic technique garanti sans identifiant ni contenu de secret.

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
