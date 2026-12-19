# Rapport de tests — Spoil Check V1.0.1 (`TEST_RESULTS.md`)

**Environnement vérifié :**
- RimWorld `1.7.5041 rev1065` (moteur **Waylith / Vulkan**, runtime `.NET 10.0`)
- Dépendances : `Ludeon.RimWorld` (Core) + `brrainz.harmony` (aucun DLC requis)
- Automation & inspection : **GABS** (profil isolé `spoilcheck-test` avec `-savedatafolder=F:\Jeux\rimMods\SpoilCheck\.testdata`) + **RimBridgeServer** (`brrainz.rimbridgeserver`)
- Mods testés : `SpoilCheck`, `SpoilCheckDemoAlpha`, `SpoilCheckDemoBeta`, `SpoilCheckDemoSynergy`, `MinimalIntegration`, ainsi qu'un mod boîte noire indépendant (`BlackBoxMod`). Aucun mod existant de l'installation personnelle n'a été modifié.

---

## 1. Synthèse de la matrice d'acceptation (T1–T8)

| ID | Scénario | Statut | Méthode de vérification |
|---|---|---|---|
| **P1** | Prototype Waylith : capture 960×540 + 320×180 en pause, hors écran, shaders Waylith, zéro UI/noms/sélections, sauvegarde/rechargement | **PASS** | Exécution en jeu via RimBridgeServer + inspection visuelle directe des PNG capturés (`MeshDrawSubmission.BeginCapture` + `CameraTextureRenderer.Current.Render` + `TryReadPixels`, ~39 ms) |
| **T1a** | Autonomie sans Spoil Check (`DemoAlpha` + `MinimalIntegration`) | **PASS** | Exécution en jeu sans `spoilcheck.mod` : `BridgeStatus=NotInstalled`, 0 erreur, 0 notification secrète, valeurs fallback respectées |
| **T1b** | Distribution sans dossier `Spoilers/` + 3 textes EN/FR + journal DevMode par ID | **PASS** | Déplacement hors répertoire de `DemoAlpha/Spoilers` avant lancement : chargement sans erreur, 3 textes résolus depuis `1.7/Languages/*/Keyed/*_Generated.xml`, IDs stables journalisés en DevMode |
| **T2** | Guide universel (butin Core, ni craft ni achat, stock accessible, conso atomique, 0-stock, confirmation spoiler, rencontre post-spoiler) | **PASS** (15/15) | Suite QA in-game `T2` : `tradeability == None`, `recipeMaker == null`, butin `MapGen_AncientTempleContents` validé (10/60 tirages), guides interdits exclus du stock, consommation atomique, refus propre à 0 stock, rencontre post-spoiler → `SpoiledAndEncountered` avec date seule, sans photo ni animation |
| **T3** | Isolation deux sauvegardes (50 % → 15 % → 50 %), option multi-secrets, décompte sans doublons, copie bidirectionnelle & menu principal | **PASS** (9/9 + test A/B) | Suite QA `T3` + alternance réelle Sauvegarde 1 (`qa_save_1_50pct` → `50%`) ↔ nouvelle partie 2 (`15%` par défaut tant que caché) ↔ rechargement Sauvegarde 1 (`50%` restauré). Aperçu et copie Local ↔ Global vérifiés (préservation des découvertes naturelles et des statuts spoilés de destination, zéro transfert implicite des options). Aperçu au menu principal vérifié visuellement en français |
| **T4** | Observation en pause, `CancelOpportunity`, occasions simultanées, brouillard, 4 niveaux de sournoiserie | **PASS** (11/11) | Suite QA `T4` : `CancelOpportunity` émet 0 lettre d'occasion manquée ; fermeture d'une 1re occasion simultanée pendant qu'une 2e reste ouverte n'émet aucune lettre prématurée ; 4 niveaux de sournoiserie vérifiés (`Ruthless` sans `LookTargets`, `Mysterious`/`Compassionate`/`Generous` sur cellule passée figée `(235, 0, 235)`) |
| **T5** | Capture photo, fallback neutre sur échec, reprise limitée à l'occasion initiale, statistiques disque & ouverture dossier, `UIScale` | **PASS** (4/4 + visuel) | Suite QA `T5` + inspection visuelle : échec simulé géré sans erreur ; reprise autorisée pendant l'occasion initiale puis verrouillée à sa fermeture ; statistiques exactes (`7 photo(s), 7.32 MB`) et bouton d'ouverture vérifiés dans les paramètres ; interface et bouton validés à `UIScale 1.0×` et `1.25×` |
| **T6** | Interactions intermods, unicité, doublons, isolation de prédicat fautif, retrait et retour de dépendance (`DemoBeta`) | **PASS** (5/5 + 3/3 + visuel) | Suite QA `T6` + cycle complet : doublon d'ID rejeté sans écraser ; `demo.synergy.luminescent_rust` référencé sous Alpha et Interactions sans diluer le total principal d'Alpha (`4`) ; prédicat fautif de `DemoBeta` isolé (`Log.ErrorOnce` + disjoncteur) ; retrait de `DemoBeta` exclut l'interaction de la progression (`0/0`) puis son retour restaure l'état `Discovered`, la date et la photo Polaroid |
| **T7** | Exemple minimal compilable (`Examples/MinimalIntegration`) avec et sans Spoil Check | **PASS** | `dotnet build -c Release` (0 erreur, 0 avertissement) + chargement et déclenchement vérifiés en jeu sans et avec Spoil Check |
| **T8** | Intégration boîte noire à partir de la seule documentation publique et des fichiers publics | **PASS** | Subagent isolé ayant consulté uniquement `README.md`, `Docs/`, `PublicBridge/SpoilCheckBridge.cs` et `SpoilCheck.CodeGen.targets` : build Release `0 erreur / 0 avertissement`, 3 Markdown + 2 Keyed XML générés, fichier tiers `GermanThirdParty.xml` vérifié intact par SHA256. Les 3 précisions documentaires identifiées ont été intégrées immédiatement dans `Docs/fr/` et `Docs/en/` |

---

## 2. Consolidation technique V1.0.1 (SC-01 à SC-05)

### Diagnostic indépendant & corrections vérifiées en jeu

| ID | Diagnostic indépendant | Correctif retenu | Vérification en jeu |
|---|---|---|---|
| **SC-01** | **Confirmé** : `RenderMapSceneForPhoto` bouclait sur `map.components[i].MapComponentUpdate()`, pouvant réexécuter de la logique métier tierce (y compris en pause), et n'avait pas de garde anti-récursion explicite. | Suppression complète de la boucle `MapComponentUpdate()`. Ajout d'une garde anti-récursion stricte (`PhotoCaptureScope.IsCapturing`), du respect strict de `EnablePhotoCapture = false` (capture auto + viseur manuel) et d'un registre opt-in purement visuel `RegisterPhotoVisualDrawer(modPackageId, Action<Map, CellRect>)` (ABI v1.1, isolé et auto-désactivé après 3 fautes). | **PASS** : `MapComponent_SideEffectProbe` sur `Map_0` mesure `before=4173, after=4173` (**0 exécution supplémentaire** pendant la capture) ; tentative récursive bloquée proprement ; halo émeraude `MoteGlow` de `DemoAlpha` toujours rendu fidèlement via le drawer purement visuel (`aad206...png`). |
| **SC-02** | **Confirmé** : `SpoilCheckBridge.EnsureBound()` ne court-circuitait pas `BridgeStatus.NotInstalled`, reparcourant `AppDomain.CurrentDomain.GetAssemblies()` à chaque appel en l'absence de Spoil Check. | Retour immédiat O(1) pour `Status == NotInstalled` après une unique vérification différée via `LongEventHandler.ExecuteWhenFinished` (préservant les initialisations tardives). Cache du `Type` ABI pendant `NotYetInitialized` + compteurs diagnostiques `AssemblyScanCount` et `ProbeAbiTypeCompatibility`. | **PASS** : Benchmark `100 000` appels consécutifs (`IsActive` + `GetEffectiveFloat`) : **sans Spoil Check (`NotInstalled`) = `7.67 ms`, `extraScans=0`** (`before=2, after=2`) ; **avec Spoil Check (`Active`) = `12.07 ms`, `extraScans=0`** (`before=1, after=1`). |
| **SC-03** | **Confirmé** : `MissedOpportunityService.ConsiderMissed` ne vérifiait pas les prérequis non visuels (`CustomPredicate`, `ColonyWitness`, `ColonistInvolved`), pouvant envoyer une lettre d'occasion manquée même quand le secret n'était jamais découvrable. | Séparation explicite dans `ObservationManager` entre prérequis non visuels et conditions visuelles (`DirectObservation`, `Inspection`), avec drapeau `WasEverEligibleForMissedLetter` vérifié par `ConsiderMissed`. | **PASS** : `CustomPredicate = () => false` émet **0** lettre d'occasion manquée après fermeture + flush ; par contraste, `CustomPredicate = () => true` non observé émet bien **1** lettre. |
| **SC-04** | **Confirmé** : `AttentiveAccumulatedSeconds` n'était jamais remis à zéro quand le joueur dézoomait ou déplaçait la caméra hors champ (comportement involontairement cumulatif). | Comportement **continu par défaut** (`AttentiveCumulative = false`) : remise à zéro sur dézoom, déplacement hors champ, changement de carte ou brouillard ; **suspension sans remise à zéro** lorsqu'un menu ou la vue monde masque la scène. Opt-in cumulatif ajouté via `<AttentiveCumulative>true</AttentiveCumulative>` et `ConfigureSecretAttentiveMode(secretId, true)` (ABI v1.1). | **PASS** : Continu accumule `1.20s` → reset à `0.00s` sur dézoom → suspendu sans reset (`1.20s`) pendant `Dialog_MessageBox` → découvert après reprise. Cumulatif préserve `1.00s` après déplacement caméra hors champ puis découvre au retour. |
| **SC-05** | Renforcement de la couverture QA et non-régression complète. | Ajout de `Actions\SC01-SC05: Run V1.0.1 Consolidation QA Suite` (21 assertions), `Benchmark 100k` et `Probe Incompatible Major Version` dans `DemoAlpha`, plus fiabilisation caméra synchrone dans `T4`/`T5`. | **PASS (65/65 + 2/2)** en une seule session RimWorld 1.7 : `SC01-SC05` (**21/21**), `Benchmark 100k` (**0 rescan**), `Incompatible Major=2 Probe` (**PASS**), `T2` (**15/15**), `T3` (**9/9**), `T4` (**11/11**), `T5` (**4/4**), `T6` (**5/5**). Capture hors écran sur **2e carte active `Map_1`** validée (`ff6f25...png`, 1.25 MB, caméra restée sur `Map_0`) et fermeture automatique du viseur 16:9 lors d'un changement de carte (`SpoilCheck_Viewfinder_WrongMap`) et quand `EnablePhotoCapture = false`. |

---

## 3. Observations visuelles vérifiées

1. **Captures photo Waylith 960×540 (`e7bb09...png`, `ad9a12...png`, `aad206...png`, `ff6f25...png`)** :
   - Orientation droite (aucune inversion verticale), terrain/colons nets, **halo émeraude `MoteGlow` Waylith fidèlement rendu** via `RegisterPhotoVisualDrawer` sans aucun appel à `MapComponentUpdate()`.
   - **Zéro UI, zéro nom de colon, zéro cadre de sélection** sur les photos.
   - Capture hors écran validée en ~35–40 ms sur la même carte (`Map_0`) **ainsi que sur une deuxième carte active (`Map_1`)** tandis que la caméra joueur reste sur `Map_0`.
2. **Interface 3 colonnes (`MainTabWindow_SpoilCheck`)** :
   - Style 100 % vanilla RimWorld, Polaroid réservé aux souvenirs, pastille numérique non-consultés sur le bouton inférieur `Spoil check`, boutons `Rename` et `Copy profiles...`, filtre et recherche sécurisée, rendu propre à `UIScale 1.0×` et `UIScale 1.25×`.
3. **Paramètres de Spoil Check et de Demo Alpha** :
   - Paramètres Spoil Check : affichage du nombre de photographies enregistrées, de l'espace disque occupé et du bouton « Ouvrir le dossier des photographies ».
   - Paramètres Demo Alpha (en partie et au menu principal en français) : bandeau contextuel de profil, case groupée avec décompte exact sans doublons, slider débloqué et ligne anonymisée verrouillée sans fuite de nom.

---

## 4. Points non vérifiés directement en automatisation ou limites techniques connues V1.0.1

- **Effets visuels tiers hors `Thing`/`Fleck`/`MapDrawer`** : depuis SC-01, `MapComponentUpdate()` n'est plus appelé lors d'une photo afin de garantir l'absence totale d'effets de bord de simulation. Un mod dessinant un shader personnalisé uniquement depuis un `MapComponent` doit enregistrer explicitement un callback visuel via `SpoilCheckBridge.RegisterPhotoVisualDrawer` (API v1.1) pour qu'il apparaisse sur la photo.
- **Sonde `Major == 2` exécutée en mémoire** : `SpoilCheckBridge.ProbeAbiTypeCompatibility` valide la logique exacte du handshake de version majeure/mineure contre un type ABI simulé `Major = 2` dans le processus RimWorld, sans charger une seconde `SpoilCheck.dll` factice séparée.
- **Lecture audio physique** : `volumeMaster` est à `0` dans le profil de test automatisé ; la présence, le chargement sans erreur et la liaison `SoundDef` des fichiers `SpoilCheck_Shutter.wav` et `SpoilCheck_PaperSlide.wav` ont été vérifiés dans les logs RimWorld, sans écoute haut-parleur.
- **Interaction manuelle souris sur le viseur 16:9** : le verrouillage/déverrouillage de `CanRetakePhoto`, le refus si `EnablePhotoCapture = false` et la fermeture automatique à expiration ou changement de carte (`SpoilCheck_Viewfinder_WrongMap`) sont vérifiés en jeu, tandis que le déplacement libre de caméra à la souris pendant l'ouverture du viseur n'a pas été piloté manuellement.
- **Suppression manuelle des photos orphelines** : conformément au cahier des charges V1, aucune suppression automatique n'est effectuée ; le bouton d'ouverture du dossier permet à l'utilisateur de gérer manuellement ses fichiers.
