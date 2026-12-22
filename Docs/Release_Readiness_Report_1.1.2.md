# Rapport final de préparation à la publication — Spoil Check V1.1.2 (API v1.2)

**Date :** 22 décembre 2026  
**Version publiable :** `V1.1.2` (API / ABI publique strictement conservée en `v1.2`)  
**Cible validée :** RimWorld `1.7.5041 rev1065` (`.NET 10.0` / Waylith), Core + Harmony (`brrainz.harmony`), aucun DLC obligatoire  
**PackageId :** `Laurient.SpoilCheck`  
**Auteur :** Laurient  
**Licence :** MIT (`LICENSE`)  
**Dépôt public GitHub :** `https://github.com/pgailloud/Rimworld-SpoilCheck`

---

## 1. Verdict final

> **VERDICT : `GO POUR PUBLICATION`**

Tous les critères d'acceptation de la V1.1.2 sont satisfaits, les deux archives finales ont été générées de façon reproductible, auditées au niveau texte et binaire (ASCII et UTF-16), et validées en jeu après extraction réelle dans un environnement isolé, avec zéro erreur bloquante et zéro secret de GeMiniMod divulgué. Seules restent les vérifications manuelles humaines post-push (accessibilité HTTP des nouveaux fichiers sur le miroir GitHub après synchronisation, et test interactif manuel optionnel de la configuration joueur sans RimBridgeServer).

---

## 2. Liste des corrections réellement apportées (Phases A à G)

1. **Phase A — Nettoyage définitif des binaires Release & audit binaire étendu** :
   - Suppression définitive des chemins `.pdb` absolus intégrés aux 5 DLL distribuées (`SpoilCheck.dll`, `SpoilCheck.BridgeTools.dll`, `SpoilCheckDemoAlpha.dll`, `SpoilCheckDemoBeta.dll`, `SpoilCheckDemoSynergy.dll`, ainsi que `MinimalIntegration.dll`) via `<DebugType>none</DebugType>`, `<DebugSymbols>false</DebugSymbols>`, `<Deterministic>true</Deterministic>` et `<PathMap>$(MSBuildProjectDirectory)=.</PathMap>` en configuration `Release`.
   - Préservation complète des `.pdb` portables en configuration `Debug` (vérifiée par compilation `Debug` dédiée : `SpoilCheck.pdb` généré).
   - Extension de `Tools/BuildReleasePackage.ps1` : extraction et contrôle des chaînes imprimables **ASCII** et **UTF-16LE** de chaque `.dll` des deux archives (zéro chemin local, zéro `.pdb`, zéro répertoire utilisateur, zéro symbole QA dans `SpoilCheck.dll`), validation XML complète et contrôle des URL GitHub `/tree/main/` vs `/blob/main/`.
2. **Phase B — Protection anti-spoiler inter-contextes (`MainTabWindow_SpoilCheck`)** :
   - **Fuite reproduite en jeu avant correction** : la bascule `Local (Hidden)` → `Global: Global Profile` conservait le filtre `Hidden` et exposait immédiatement `Natural: 0/7`, les catégories vides et les titres cachés.
   - **Correctif strictement interne (API v1.2 intacte)** : ajout d'un compteur de génération de contexte (`globalContextEpoch`), suivi de `(observedContextEpoch, observedProfileId, observedProfileIsGlobal)` et appel de `SyncContextBeforeRenderOrAction()` **avant tout rendu** dans `PostOpen()`, `DoWindowContents()`, `FocusSecret()` et les callbacks Local ↔ Global ; appels à `ResetStateForContextChange()` / `MarkContextChanged()` depuis `StartedNewGame()`, `LoadedGame()` (y compris rechargement de la même colonie), `GenScene.GoToMainMenu` et `SpoilCheckTestSessionManager`.
   - Réinitialisation complète des filtres (`Discovered`), recherche, sélections, tri et 3 positions de défilement sur tout changement de contexte, tout en préservant le filtre volontaire lors d'une simple fermeture/réouverture d'onglet dans la même colonie/même profil, et en préservant `FocusSecret()` depuis une notification/lettre.
3. **Phase C — Intégration définitive du dépôt GitHub (`https://github.com/pgailloud/Rimworld-SpoilCheck`)** :
   - Ajout de `<url>https://github.com/pgailloud/Rimworld-SpoilCheck</url>` dans `About/About.xml` et les 3 `DemoMods/*/About/About.xml`.
   - Remplacement intégral de tous les placeholders (`0` placeholder restant) et distinction vérifiée `/tree/main/` (dossiers) vs `/blob/main/` (fichiers).
4. **Phase D — Documentation bilingue des démonstrations et des sources** :
   - Création de `Docs/fr/DemoMods.md` et `Docs/en/DemoMods.md` (inclus dans le paquet principal) avec liens directs GitHub, présentation pédagogique sans spoiler, guide d'installation débutant pas à pas, section moddeurs et rappel `<loadAfter><li>Laurient.SpoilCheck</li></loadAfter>`.
   - Maillage de liens depuis `README.md`, `Docs/*/QuickStart.md`, `Docs/*/Advanced_And_Migration.md` et `Docs/Steam_Workshop_Description_1.1.2.md`.
5. **Phase E — Archive indépendante des démonstrations (`dist/SpoilCheck-DemoMods-1.1.2.zip`)** :
   - Automatisation et audit complet de la seconde archive contenant uniquement `SpoilCheckDemoAlpha/`, `SpoilCheckDemoBeta/` et `SpoilCheckDemoSynergy/` (About, LoadFolders, 1.7/Assemblies, 1.7/Languages EN/FR ; zéro copie du framework, zéro `Source/`, `Spoilers/`, `*.pdb`, `bin/`, `obj/`).
6. **Phase F — Finalisation Workshop & README** :
   - Ajout de la déclaration de **Transparence sur le développement** / **Development Transparency** (IA) dans `Docs/Steam_Workshop_Description_1.1.2.md` (EN & FR) et `README.md`.
   - Ajout de la section **Demo Mods & Source Code** / **Démonstrations et code source**.
   - Reformulation honnête des promesses techniques (suppression de *"zero errors"* et *"100% playable"*).
7. **Phase G — Contrôle des ressources promotionnelles & recapture `04_secret_options_unlock.png`** :
   - Réservation de la ligne technique `[Debug]` de `DemoAlphaMod.cs` au mode `Prefs.DevMode == true` ; en `DevMode OFF`, aucune information technique ne révèle le nom, la valeur ou la fonction d'une option encore verrouillée.
   - Recapture propre en `DevMode OFF` de `Docs/promo_1.1.2/04_secret_options_unlock.png`.
   - Validation visuelle inchangée des 5 autres captures (`01`, `02`, `03`, `05`, `06`), de `About/Preview.png` (`1024×576`, `923,8 Ko`) et de `About/ModIcon.png` (`128×128` RGBA, `20,6 Ko`).

---

## 3. Fichiers créés ou modifiés (depuis V1.1.1)

- **Code & projets** : `Source/SpoilCheck/SpoilCheck.csproj`, `Source/SpoilCheck.BridgeTools/SpoilCheck.BridgeTools.csproj`, `Source/SpoilCheck/UI/MainTabWindow_SpoilCheck.cs`, `Source/SpoilCheck/Profiles/ProfileManager.cs`, `Source/SpoilCheck/Patches/HarmonyPatches.cs`, `Source/SpoilCheck/Testing/SpoilCheckTestSessionManager.cs`, `Source/SpoilCheck/Testing/SpoilCheckTestingDebugActions.cs`, `Source/SpoilCheck/Core/SpoilCheckDebugTestRunner.cs`, `Source/SpoilCheck/Compat/ModCompatibilityManager.cs`, `DemoMods/SpoilCheckDemoAlpha/Source/SpoilCheckDemoAlpha/DemoAlphaMod.cs`, les 3 `DemoMods/*/*.csproj`, `Examples/MinimalIntegration/Source/MinimalIntegration/MinimalIntegration.csproj`, `Tests/PublicBridgeDocConformance/PublicBridgeDocConformance.csproj`.
- **Métadonnées, langue, licence, art & packaging** : `LICENSE`, `.gitignore`, `About/About.xml`, `About/Preview.png`, `About/ModIcon.png`, les 3 `DemoMods/*/About/About.xml`, `1.7/Languages/English/Keyed/SpoilCheck_Keys.xml`, `1.7/Languages/French/Keyed/SpoilCheck_Keys.xml`, `Tools/BuildReleasePackage.ps1`.
- **Documentation & captures** : `README.md`, `TEST_RESULTS.md`, `Docs/fr/DemoMods.md`, `Docs/en/DemoMods.md`, `Docs/fr/QuickStart.md`, `Docs/en/QuickStart.md`, `Docs/fr/Advanced_And_Migration.md`, `Docs/en/Advanced_And_Migration.md`, `Docs/fr/Versioning_And_Changelog.md`, `Docs/en/Versioning_And_Changelog.md`, `Docs/Steam_Workshop_Description_1.1.2.md`, `Docs/Publication_Guide_1.1.2.md`, `Docs/Release_Readiness_Report_1.1.2.md`, `Docs/promo_1.1.2/01..06_*.png`.

---

## 4. Archives finales, tailles et empreintes SHA-256

| Archive | Chemin exact | Fichiers | Taille | Empreinte SHA-256 |
|---|---|---|---|---|
| **Framework principal** | `F:\Jeux\rimMods\SpoilCheck\dist\SpoilCheck-1.1.2.zip` | `63` | `1 356 006` octets | `C2764CD38DDA382B10036C8CD36CFC7BAF0045D45224B1719CD4F99BDDA2CDE8` |
| **Démonstrations (indépendant)** | `F:\Jeux\rimMods\SpoilCheck\dist\SpoilCheck-DemoMods-1.1.2.zip` | `15` | `71 524` octets | `1ABA1F3B859371841F3ECDEE95CB5902CF154337BE34CF1A476FAEA72B3CA8C0` |

**Localisation des descriptions Steam Workshop prêtes à copier (EN & FR BBCode) :** [Docs/Steam_Workshop_Description_1.1.2.md](Steam_Workshop_Description_1.1.2.md)

**Ordre recommandé des captures promotionnelles sur le Steam Workshop (`Docs/promo_1.1.2/`) :**
1. `01_main_ui_discoveries.png`
2. `02_polaroid_memory.png`
3. `03_hidden_secret_and_hints.png`
4. `04_secret_options_unlock.png`
5. `05_settings_and_compat.png`
6. `06_spoiler_alert_dev.png`

---

## 5. Matrice complète des contrôles (Phase H)

### 5.1. Validation technique & audit des archives

| Contrôle | Statut | Détail vérifié |
|---|---|---|
| Compilation `Release` du framework (`SpoilCheck.csproj`) | **PASS** | `0 erreur / 0 avertissement`, build déterministe, `0` fuite ASCII/UTF-16. |
| Compilation `Release` du compagnon (`SpoilCheck.BridgeTools.csproj`) | **PASS** | `0 erreur / 0 avertissement`, `0` fuite ASCII/UTF-16, zéro copie de `RimBridgeServer.Sdk.dll`. |
| Préservation du débogage local (`Debug`) | **PASS** | Compilation `-c Debug` génère `SpoilCheck.pdb` (`True`). |
| Compilation `Release` des 3 démos & de `MinimalIntegration` | **PASS** | `0 erreur / 0 avertissement` sur les 4 projets, `0` fuite ASCII/UTF-16 dans leurs DLL. |
| Compilation `T9 PublicBridgeDocConformance` (`TreatWarningsAsErrors=true`) | **PASS** | `0 erreur / 0 avertissement` sur toutes les signatures v1.0 / v1.1 / v1.2 sans `CS0121`. |
| Compilation indépendante des sources extraites de `SpoilCheck-1.1.2.zip` | **PASS** | Compilation de `<extrait>/SpoilCheck/Source/SpoilCheck/SpoilCheck.csproj` : `0 erreur / 0 avertissement`. |
| Audit binaire ASCII & UTF-16 des 5 DLL des deux ZIP | **PASS** | `0` chemin local (`F:\`, `C:\Users\`, `/Users/`, `/home/`), `0` `.pdb`, `0` symbole QA dans `SpoilCheck.dll`. |
| Validité XML, versions (`1.1.2`), PackageId (`Laurient.SpoilCheck`), licence `MIT` | **PASS** | 100 % des XML parsés sans erreur ; cohérence des métadonnées et `LICENSE` présent. |
| Reproductibilité double-passe (Complément 4) & correspondance dossiers/ZIP | **PASS** | Pass 1 vs Pass 2 : `63/63` fichiers identiques (`0` diff SHA-256) pour `SpoilCheck-1.1.2.zip`, `15/15` (`0` diff SHA-256) pour `SpoilCheck-DemoMods-1.1.2.zip` ; correspondance exacte avec `dist/SpoilCheck/` et `dist/SpoilCheck-DemoMods/`. |
| Audit liens Markdown relatifs & GitHub `/tree/main/` vs `/blob/main/` | **PASS** | `0` lien relatif cassé dans le paquet extrait ; `0` erreur `/tree/main/` vs `/blob/main/` vis-à-vis de la structure du dépôt. |
| Accessibilité HTTP en ligne des nouveaux fichiers sur GitHub après push | **À VÉRIFIER MANUELLEMENT** | Aucun `git push` effectué : vérifier les 12 URL listées dans [Publication_Guide_1.1.2.md](Publication_Guide_1.1.2.md) §2 après synchronisation du miroir. |

### 5.2. Validation en jeu sur les archives extraites (Scénarios A à J + Compléments 1 & 2)

| Scénario | Statut | Preuve observée en jeu (sur archives extraites, zéro sauvegarde personnelle touchée) |
|---|---|---|
| **A** — Core + Harmony + `SpoilCheck` (extrait), **sans GABS ni mod compatible** | **PASS** | `Player.log` (`2026-12-22 20:11:35`) : `[SpoilCheck] Initialized API v1.2 for RimWorld 1.7 / Waylith.`, **0 erreur, 0 avertissement**, `GlobalProfile.xml` créé, sortie propre (`CloseMainWindow`). |
| **Complément 1** — Core + Harmony + `SpoilCheck` + **3 démos extraites**, **sans GABS** | **PASS** *(démarrage)* / **À VÉRIFIER MANUELLEMENT** *(UI interactive sans GABS)* | Démarrage et chargement des 4 archives extraites sans RimBridgeServer confirmés (`Player.log` `2026-12-22 20:11:55` : **0 erreur, 0 avertissement**, `GlobalProfile.xml` créé). L'ouverture manuelle de l'onglet et une découverte au clic sans RimBridgeServer restent à contrôler manuellement si souhaité (les mêmes binaires extraits ont été validés interactivement en B/E/H). |
| **B** — Core + Harmony + `SpoilCheck` + **3 démos extraites** (avec GABS) | **PASS** | `get_mod_configuration_status` : `0` erreur d'ordre, `0` dépendance manquante, `0` avertissement de version, les 4 mods chargés en `1.1.2`. |
| **C + Complément 2** — **3 démos extraites SANS Spoil Check** | **PASS** | `0` erreur, `0` avertissement de dépendance. Paramètres autonomes vérifiés (`DemoAlpha`: `OrdinaryToggle=true`, `FallbackSporePotencyPct=15`, `FallbackHarmonicBloom=false` ; `DemoBeta`: `FallbackLanternRadius=6`), contrôles de secours rendus dans `Dialog_ModSettings`, `BridgeStatus=NotInstalled`, `100 000` appels bridge en `7,23 ms` (`0` rescan), scène Waylith autonome active (`handle=0`), interaction neutre (`validated=False`, `0` notification). |
| **D** — Outils GABS / RimBridgeServer sur binaire `Release` final | **PASS** | Les 5 outils `spoilcheck/*` de `SpoilCheck.BridgeTools.dll` actifs et fonctionnels sur le binaire `Release` sans code QA (`gabsConnectionObserved: true`, `0` action `SpoilCheck QA`). |
| **E & G** — Partie neuve, découverte naturelle, sauvegarde, arrêt complet, redémarrage (`DevMode OFF`), rechargement & intégrité Polaroids | **PASS** | 3 découvertes fictives (`demo.alpha.glowing_cap`, `demo.alpha.spore_burst`, `demo.synergy.luminescent_rust`), sauvegarde `PhaseH_ColonyA_Discovered.rws`, arrêt complet, relance en `DevMode OFF` et rechargement : `Discovered: 3` restauré (`0` erreur) ; intégrité vérifiée via Pillow sur les 6 PNG persistés (`3 × 960×540` + `3 × 320×180` RGBA). |
| **F** — Isolation multi-colonies & profil global | **PASS** | Colonie A : `Discovered: 3` ; Colonie B neuve : `Discovered: 0` ; `GlobalProfile.xml` : `<records />` et `<optionValues />` vides. |
| **H (Phase B — 8 cas)** — Filtres anti-spoiler & changements de contexte | **PASS** | Fuite reproduite avant fix (`Local Hidden` → `Global` exposait `0/7`). Après fix, les 8 cas passent : (1) colonie vierge `Discovered: 0`, (2) sélection volontaire `Hidden`, (3) fermeture/réouverture même colonie/profil conserve `Hidden`, (4) `Local ↔ Global` réinitialise immédiatement à `Discovered: 0` dans les deux sens, (5) rechargement direct de la même colonie réinitialise à `Discovered`, (6) retour menu principal + nouvelle partie réinitialise à `Discovered`, (7) redémarrage complet réinitialise à `Discovered`, (8) ouverture depuis lettre `Letter_1` (`Sudden Spore Cascade`) conserve le ciblage `FocusSecret()` sur les frames suivantes. |
| **I & J** — Modes `TechnicalTesting` / `SecretTesting`, alerte 5 s, isolation & annulation | **PASS** | `TechnicalTesting` bloque la découverte (`validated=False`) ; `SecretTesting` exécute l'alerte réelle `5 008 ms` en pause (`ready: true`, `isolatedSandboxActive: true`, `MainTabWindow` réinitialisé sur `Test Sandbox (Local)`) ; découverte isolée (`Discovered: 1` en sandbox) ; `end_test_session` restaure `Normal`, purge `_TestSession_*` (`6` vrais PNG intacts) ; annulation en cours d'alerte (`SecretTestingPendingAlert → TechnicalTesting → Normal`) propre. |
| **Rétrocompatibilité (H3)** — Bridges v1.0 / v1.1 / v1.2, `Major=2`, `T9` | **PASS** | `V1.1-CROSS-ABI: 10/10 PASS`, `Incompatible ABI Major=2 + SC-06: PASS`, `T9: 0 erreur / 0 avertissement`, `0` GeMiniMod modifié. |

---

## 6. Limitations connues et points restant à vérifier manuellement

1. **Vérification manuelle post-push des liens GitHub** : confirmer les 12 URL listées dans [Publication_Guide_1.1.2.md](Publication_Guide_1.1.2.md) §2 après le `git push` humain et la synchronisation du miroir GitHub.
2. **Test interactif manuel sans RimBridgeServer (Complément 1)** : le démarrage et le chargement sans erreur de `Core + Harmony + SpoilCheck + 3 démos extraites` sans GABS ont été validés via `Player.log` ; si souhaité, réaliser un clic manuel rapide d'ouverture de l'onglet lors du contrôle final avant upload Workshop.
3. **Limites fonctionnelles connues de la V1 (documentées)** : pas de validation rétroactive d'événements ponctuels survenus avant installation, perte du profil local uniquement si une sauvegarde est réenregistrée après désinstallation de Spoil Check (profil global et photos conservés), un seul profil global sans synchronisation automatique, pas de suppression automatique des photos orphelines, et nécessité de sauvegardes dédiées pour `SecretTesting` (la simulation RimWorld elle-même n'est pas annulée par le bac à sable Spoil Check).
4. **Action humaine finale** : le push Git, le tag `v1.1.2`, la création de la GitHub Release `v1.1.2` et l'upload Steam Workshop restent entièrement sous votre contrôle selon [Publication_Guide_1.1.2.md](Publication_Guide_1.1.2.md).
