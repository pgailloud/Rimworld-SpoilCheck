# Rapport de tests — Spoil Check V1 (`TEST_RESULTS.md`)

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

## 2. Observations visuelles vérifiées

1. **Captures photo Waylith 960×540 (`e7bb09...png`, `ad9a12...png`)** :
   - Orientation droite (aucune inversion verticale), terrain/colons nets, **halo émeraude `MoteGlow` Waylith fidèlement rendu**.
   - **Zéro UI, zéro nom de colon, zéro cadre de sélection** sur les photos.
   - Capture hors écran validée en ~39 ms alors que la caméra joueur restait figée dans le coin sud-ouest `(15, 15)` de la carte.
2. **Interface 3 colonnes (`MainTabWindow_SpoilCheck`)** :
   - Style 100 % vanilla RimWorld, Polaroid réservé aux souvenirs, pastille numérique non-consultés sur le bouton inférieur `Spoil check`, boutons `Rename` et `Copy profiles...`, filtre et recherche sécurisée, rendu propre à `UIScale 1.0×` et `UIScale 1.25×`.
3. **Paramètres de Spoil Check et de Demo Alpha** :
   - Paramètres Spoil Check : affichage du nombre de photographies enregistrées, de l'espace disque occupé et du bouton « Ouvrir le dossier des photographies ».
   - Paramètres Demo Alpha (en partie et au menu principal en français) : bandeau contextuel de profil, case groupée avec décompte exact sans doublons, slider débloqué et ligne anonymisée verrouillée sans fuite de nom.

---

## 3. Points non vérifiés directement en automatisation ou limites connues V1

- **Rendu multi-cartes simultané (deux colonies actives sur deux cartes différentes en même temps)** : le code bascule proprement `PhotoCaptureScope.CaptureMap` et restaure `Find.CurrentMap.skyManager`, mais seul le scénario mono-carte + hors-écran lointain a été exécuté en automatisation dans `spoilcheck-test`.
- **Lecture audio physique** : `volumeMaster` est à `0` dans le profil de test automatisé ; la présence, le chargement sans erreur et la liaison `SoundDef` des fichiers `SpoilCheck_Shutter.wav` et `SpoilCheck_PaperSlide.wav` ont été vérifiés dans les logs RimWorld, sans écoute haut-parleur.
- **Interaction manuelle souris sur le viseur 16:9** : le verrouillage/déverrouillage de `CanRetakePhoto` et la fermeture automatique à expiration sont vérifiés par code et QA `T5`, tandis que le déplacement libre de caméra pendant que le viseur est ouvert n'a pas été piloté manuellement à la souris.
- **Compatibilité de l'ABI face à une future `Major == 2`** : la logique de détection (`ExpectedAbiMajorVersion = 1`) est implémentée dans `SpoilCheckBridge.cs`, non exercée contre une fausse DLL `Major == 2`.
- **Suppression manuelle des photos orphelines** : conformément au cahier des charges V1, aucune suppression automatique n'est effectuée ; le bouton d'ouverture du dossier permet à l'utilisateur de gérer manuellement ses fichiers.
