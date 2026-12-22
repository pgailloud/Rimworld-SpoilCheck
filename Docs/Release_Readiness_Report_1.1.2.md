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

La dernière passe de packaging (séparation stricte joueur / développeur, README joueur bilingue, renforcement des liens développeurs Workshop & documentation de versionnage du bridge, audit automatisé post-ZIP sur les deux archives, compilation indépendante depuis export Git pur, contrôle ciblé `FocusSecret()` en jeu et validations sur les nouvelles archives extraites) a abouti avec **100 % de réussite**, **0 modification C# nécessaire** et **5/5 DLL strictement identiques bit-à-bit** à la distribution V1.1.2 précédemment validée par Codex.

---

## 2. Synthèse de la dernière passe de packaging (Phases A à I)

1. **Phase A — Séparation joueur / développeur (`Tools/BuildReleasePackage.ps1`)** :
   - Passage à une **liste blanche explicite** pour la distribution joueur (`About/`, `1.7/{Assemblies,BridgeTools,Defs,Languages,Patches,Sounds,Textures}`, `LoadFolders.xml`, `LICENSE`, `README.md`), ramenant le paquet joueur de `63` à **`20` fichiers** strictement dédiés à l'exécution.
   - Conservation de `1.7/Assemblies/SpoilCheck.dll` et du compagnon facultatif `1.7/BridgeTools/SpoilCheck.BridgeTools.dll`.
   - Exclusion et mise en liste noire de `Source/`, `PublicBridge/` et `Docs/` dans la distribution joueur (tout en conservant l'intégralité de ces dossiers dans le dépôt GitHub).
2. **Phase B — README spécifique aux joueurs (`Docs/Distribution/README_Player.md`)** :
   - Création d'un README concis bilingue (English + Français) copié en `README.md` à la racine de `dist/SpoilCheck/` et de `dist/SpoilCheck-1.1.2.zip`.
   - Conservation intégrale du `README.md` racine du dépôt pour GitHub/développeurs.
   - Zéro lien relatif vers un fichier exclu (seul lien relatif interne : `[LICENSE](LICENSE)` ; liens GitHub absolus vérifiés pour la documentation, les démonstrations, le bridge et les sources).
3. **Phase C — Workshop & `About/About.xml`** :
   - Mise à jour de [Docs/Steam_Workshop_Description_1.1.2.md](Steam_Workshop_Description_1.1.2.md) (EN & FR) : deux sections distinctes (démonstrations joueurs + ressources développeurs), mention explicite de la distribution séparée sur GitHub sous licence MIT, ajout des liens directs complets (`Source/`, `Docs/{en,fr}/`, `QuickStart.md`, `API_Reference.md`, `PublicBridge/SpoilCheckBridge.cs`, `Examples/MinimalIntegration/`, `DemoMods/`, `Tools/SpoilCheckTextGen/`, `DemoMods.md`) priorisés par langue, déclarations de transparence IA conservées intactes.
   - Mise à jour de [About/About.xml](../About/About.xml) pour indiquer explicitement que `SpoilCheckBridge.cs`, les sources et la documentation sont distribués séparément sur GitHub.
4. **Phase D — Documentation développeur & versionnage du bridge** :
   - Mise à jour bilingue de `README.md`, `Docs/{fr,en}/QuickStart.md`, `Docs/{fr,en}/DemoMods.md`, `Docs/{fr,en}/Advanced_And_Migration.md` et `Docs/{fr,en}/Versioning_And_Changelog.md` : récupération depuis GitHub, copie intégrée dans le dépôt du mod tiers, épinglage sur tag publié dès disponibilité, interdiction de pointer vers un dossier Steam Workshop, tableau clair `main` vs tag Git vs copie embarquée, rappel `<loadAfter><li>Laurient.SpoilCheck</li></loadAfter>`, exclusivement URLs GitHub publiques (`0` référence Forgejo).
5. **Phase E — Vérification automatisée post-ZIP (`Tools/BuildReleasePackage.ps1`)** :
   - Après création de chaque ZIP (`SpoilCheck-1.1.2.zip` et `SpoilCheck-DemoMods-1.1.2.zip`), réouverture directe (`ZipFile::OpenRead`), vérification d'intégrité et détection de doublons, contrôle des racines attendues, extraction isolée, comparaison exhaustive de la liste de fichiers et des **SHA-256 fichier par fichier** vs dossier de préparation, vérification des listes blanches/noires, validité XML, hygiène texte/liens et hygiène binaire ASCII/UTF-16LE + QA directement sur les fichiers extraits du ZIP. Code de sortie non nul sur toute anomalie.
6. **Phase F — Compilation indépendante depuis export Git pur (`git archive`)** :
   - Export direct sans ajout manuel du commit local `a82ec464947f14efebefc7d38ccc6046bb8a3921` : compilation `Release` réussie (`0 erreur / 0 avertissement`) des **8 projets** (`SpoilCheckTextGen`, `SpoilCheck`, `SpoilCheck.BridgeTools`, `DemoAlpha`, `DemoBeta`, `DemoSynergy`, `MinimalIntegration`, `T9 PublicBridgeDocConformance`) + exécution complète réussie de `Tools/BuildReleasePackage.ps1` depuis l'export pur (confirmant notamment la présence suivie par Git de `Docs/Distribution/README_Player.md` et `PublicBridge/SpoilCheckBridge.cs`).
   - **Prérequis externes documentés pour recompiler depuis le dépôt** : SDK **.NET 10.0**, installation locale **RimWorld 1.7** (`-p:RimWorldDir=...` fournissant `Assembly-CSharp.dll`, `UnityStubs.dll`, `Waylith.dll`), **Harmony** (`0Harmony.dll` pour le framework) et **RimBridgeServer SDK** (uniquement pour `SpoilCheck.BridgeTools`, résolu automatiquement depuis les références configurées / Workshop).
7. **Phase G — Contrôle ciblé anti-spoiler (`FocusSecret()` avec `stateFilter == null`)** :
   - **Aucun défaut observé — 0 ligne C# modifiée.**
   - Vérifié en jeu en 5 étapes complètes sur les nouvelles archives extraites :
     1. Sélection volontaire de **All states** (`stateFilter == null`) dans la colonie A.
     2. Fermeture de l'onglet Spoil Check.
     3. Déclenchement de `demo.alpha.spore_burst` et clic sur **Open Spoil Check card** depuis `Letter_0`.
     4. Dans le **même contexte** (même colonie, même profil Local), **All states** est conservé et la fiche ciblée (`Sudden Spore Cascade`) s'affiche correctement.
     5. Après **changement de profil** (`Local (All states)` → `Global`, et inversement `Global (All states)` → clic lettre locale `Letter_1` `Luminescent Rust Spores`), puis après **changement de colonie** (Colonie A `All states` → Menu principal → Colonie B), `SyncContextBeforeRenderOrAction()` réinitialise immédiatement `stateFilter` sur **`Discovered`**, sans fuite d'aucun secret caché ni perte du ciblage sur la fiche demandée.

---

## 3. Archives finales, arborescences & comparaison bit-à-bit des DLL

### 3.1. Nouvelles archives finales

| Archive | Chemin exact | Fichiers | Taille | Empreinte SHA-256 |
|---|---|---|---|---|
| **Framework joueur (Workshop + manuel)** | `F:\Jeux\rimMods\SpoilCheck\dist\SpoilCheck-1.1.2.zip` | `20` | `1 183 844` octets (`1 156,1 Ko`) | `7C06A15212471B9B5D0B532905E84C51827C25380F5EBB80A727E958C0CDE20F` |
| **Mods de démonstration (indépendant)** | `F:\Jeux\rimMods\SpoilCheck\dist\SpoilCheck-DemoMods-1.1.2.zip` | `15` | `71 524` octets (`69,8 Ko`) | `4F8C31F386EA9E02B9D38AB519ABF9AF445C6025DBBFBBACFB25FD2939CF6E7C` |

Les arborescences complètes (20 fichiers joueur / 15 fichiers démonstrations) sont détaillées dans [Publication_Guide_1.1.2.md](Publication_Guide_1.1.2.md) §1.

### 3.2. Comparaison des 5 DLL avec la précédente distribution V1.1.2 validée

| Binaire dans les archives finales | Empreinte SHA-256 | Identique à la référence Codex ? |
|---|---|---|
| `SpoilCheck/1.7/Assemblies/SpoilCheck.dll` | `AB28EA2D2F6397446C6C372F09C65608CA64D06967E1AE83C1243AA97438FA2B` | **OUI (bit-à-bit identique)** |
| `SpoilCheck/1.7/BridgeTools/SpoilCheck.BridgeTools.dll` | `69634059A9EE5143EE0402B0A7520E6B40B85B724D99060986FB5F4CE1AD72BB` | **OUI (bit-à-bit identique)** |
| `SpoilCheckDemoAlpha/1.7/Assemblies/SpoilCheckDemoAlpha.dll` | `B095270954E9B64DE0CAA7DF5ACB57F79624CA5E18AAC1C8D3999058D86E92C2` | **OUI (bit-à-bit identique)** |
| `SpoilCheckDemoBeta/1.7/Assemblies/SpoilCheckDemoBeta.dll` | `511361E86D8E57C07534951BAD301DBE9455A89358C63B6BA3B7EA04FF9C5F97` | **OUI (bit-à-bit identique)** |
| `SpoilCheckDemoSynergy/1.7/Assemblies/SpoilCheckDemoSynergy.dll` | `8FE302C307EE1DCC39740FC318C866BA47477244AFD8231E2C44C213A9CFB65F` | **OUI (bit-à-bit identique)** |

---

## 4. Validations exécutées : dernière passe vs résultats historiques

### 4.1. Validations fraîchement exécutées pendant cette dernière passe (nouvelles archives 20 / 15 fichiers)

| Contrôle | Statut | Preuve observée |
|---|---|---|
| Reproductibilité double-passe + audit **post-ZIP** des 2 nouvelles archives | **PASS** | `20/20` fichiers (`SpoilCheck`) et `15/15` fichiers (`SpoilCheck-DemoMods`) 100 % identiques SHA-256 sur 2 exécutions ; réouverture ZIP, égalité SHA-256 fichier par fichier, absence de `Source/`/`PublicBridge/`/`Docs/`, XML, liens et scan ASCII/UTF-16LE/QA : `0` anomalie. |
| Audit liens publics & absence Forgejo (17 fichiers Markdown) | **PASS** | `0` référence Forgejo/placeholder, `0` lien relatif cassé dans le paquet joueur, `0` erreur `/tree/main/` vs `/blob/main/`. |
| Comparaison bit-à-bit des 5 DLL | **PASS** | `5/5` empreintes SHA-256 strictement identiques à la référence Codex validée. |
| **Phase F** — Export Git pur (`git archive a82ec46...`) : 8 projets + packaging | **PASS** | `0 erreur / 0 avertissement` sur `SpoilCheckTextGen`, `SpoilCheck`, `SpoilCheck.BridgeTools`, `DemoAlpha`, `DemoBeta`, `DemoSynergy`, `MinimalIntegration`, `T9 PublicBridgeDocConformance` + exécution complète de `Tools/BuildReleasePackage.ps1` réussie. |
| **H1** — Core + Harmony + paquet joueur extrait (`20` fichiers), **sans GABS ni démo** | **PASS** | `Player.log` (`2026-12-22 20:43:47`) : `[SpoilCheck] Initialized API v1.2 for RimWorld 1.7 / Waylith.`, `GlobalProfile.xml` créé, **`0` erreur, `0` avertissement**. |
| **H1b** — Core + Harmony + paquet joueur extrait (`20` fichiers) + **3 démos extraites**, **sans GABS ni RimBridgeServer** | **PASS** *(démarrage & chargement)* / **À VÉRIFIER MANUELLEMENT** *(clics interactifs sans GABS)* | `Player.log` (`2026-12-22 20:45:06`) + `ModsConfig.xml` post-démarrage : les 4 mods extraits chargés sans erreur, `GlobalProfile.xml` créé, **`0` erreur, `0` avertissement, `0` dépendance manquante**. |
| **H2** — Paquet joueur extrait (`20` fichiers) + 3 démos extraites + compagnon `BridgeTools` (GABS) | **PASS** | `get_mod_configuration_status` : `0` problème de config/ordre/dépendance ; `get_bridge_status` : `SpoilCheck.BridgeTools` enregistré (`5` outils `spoilcheck/*`, `0` erreur) ; `0` action `SpoilCheck QA` ; `SecretTesting` alerte `5 012 ms`, découverte `demo.alpha.spore_burst` + interaction `demo.synergy.luminescent_rust` avec captures Waylith `141` commandes ; `rimbridge/list_logs(Warning)` : `[]` (`0` alerte/erreur). |
| **Phase G** — `FocusSecret()` avec `stateFilter == null` (*All states*) | **PASS** | 5 étapes vérifiées en jeu : conservation volontaire dans un même contexte (`Letter_0`), réinitialisation immédiate sur `Discovered` lors de `Local → Global`, lors d'un clic lettre `Global (All states) → Local` (`Letter_1`), et lors d'un changement de colonie (`Colonie A All states → Menu → Colonie B`). |
| Sécurité des 4 jonctions de développement (`Mods/`) | **PASS** | Vérifiées avant, protégées par `try/finally`, restaurées et vérifiées cible par cible après les tests ; `_scratch/` supprimé ; `.testdata/Config/ModsConfig.xml` restauré. |

### 4.2. Validations historiques V1.1.2 conservées (exécutées sur les mêmes 5 DLL bit-à-bit identiques)

Les scénarios complets suivants ont déjà été exécutés et validés sur exactement les mêmes binaires (`TEST_RESULTS.md` §00 à §3) et n'ont subi aucune modification fonctionnelle :
- **Scénario C + Complément 2** : 3 démos sans Spoil Check (`0` erreur, comportement autonome réel, `100 000` appels en `7,23 ms`).
- **Scénarios E, F, G** : persistance réelle en mode **Normal** après redémarrage complet (`DevMode OFF`), intégrité Pillow des 6 PNG Polaroid, isolation multi-colonies / Global.
- **Scénario H (8 cas)** : cycle complet de réinitialisation de contexte (reproduction avant fix + validation 8/8 après fix).
- **Scénarios I & J / V1.1.1 (17/17)** : `TechnicalTesting`, `SecretTesting`, série de 30 découvertes avec 1 alerte, préférences 5 s / 10 s / `showSpoilerAlert`, annulation d'alerte, récupération déconnexion/crash/TTL.
- **Rétrocompatibilité & cœur** : Cross-ABI v1.0 / v1.1 / v1.2 (`10/10`), `Major=2`, `T9`, `V1.1-A` (50 000 tirages Core), `V1.1-BC` (`23/23`), `V1.1-G` (`10/10`), `SC01-SC08` (`25/25`).
- **Identité visuelle & captures** : `About/Preview.png` (`1024×576`, `923,8 Ko`), `About/ModIcon.png` (`128×128`), 6 captures `Docs/promo_1.1.2/01..06_*.png` propres (`DevMode OFF`, ligne `[Debug]` de Demo Alpha réservée au mode développeur).

---

## 5. Fichiers modifiés pendant cette dernière passe

- **Packaging & métadonnées** : `Tools/BuildReleasePackage.ps1`, `About/About.xml`.
- **README joueur & descriptions Workshop** : `Docs/Distribution/README_Player.md` *(créé)*, `Docs/Steam_Workshop_Description_1.1.2.md`.
- **Documentation FR/EN** : `README.md`, `Docs/fr/QuickStart.md`, `Docs/en/QuickStart.md`, `Docs/fr/DemoMods.md`, `Docs/en/DemoMods.md`, `Docs/fr/Advanced_And_Migration.md`, `Docs/en/Advanced_And_Migration.md`, `Docs/fr/Versioning_And_Changelog.md`, `Docs/en/Versioning_And_Changelog.md`.
- **Dossier de publication & tests** : `Docs/Publication_Guide_1.1.2.md`, `Docs/Release_Readiness_Report_1.1.2.md`, `TEST_RESULTS.md`.
- **Code C# & GeMiniMods** : **aucune modification** (`0` fichier C# touché, `0` GeMiniMod modifié).

---

## 6. Contrôles restant à effectuer manuellement par le propriétaire

1. **Checklist humaine en 8 étapes** décrite dans [Publication_Guide_1.1.2.md](Publication_Guide_1.1.2.md) §2 (vérification locale → push Forgejo → synchronisation miroir GitHub → vérification HTTP `200` des nouveaux liens incluant `Docs/Distribution/README_Player.md` → tag + GitHub Release `v1.1.2` → ajout des 2 ZIP → vérification des téléchargements publics → upload Steam Workshop de `dist/SpoilCheck/`).
2. **Test interactif manuel optionnel sans RimBridgeServer (H1b)** : le démarrage et le chargement sans erreur de `Core + Harmony + SpoilCheck (20 fichiers) + 3 démos extraites` sans GABS sont confirmés via `Player.log` et `ModsConfig.xml` ; une ouverture manuelle de l'onglet en jeu sans RimBridgeServer peut être effectuée lors du contrôle humain final si souhaité.
3. **Emplacement des textes prêts à copier** :
   - Descriptions Workshop EN & FR (BBCode) : [Docs/Steam_Workshop_Description_1.1.2.md](Steam_Workshop_Description_1.1.2.md)
   - Notes de publication GitHub EN & FR : [Docs/Publication_Guide_1.1.2.md](Publication_Guide_1.1.2.md) §3
   - Ordre des 6 captures promotionnelles (`Docs/promo_1.1.2/`) : `01` → `02` → `03` → `04` → `05` → `06` ([Publication_Guide_1.1.2.md](Publication_Guide_1.1.2.md) §4).
