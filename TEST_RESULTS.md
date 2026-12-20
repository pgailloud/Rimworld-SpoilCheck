# Rapport de tests — Spoil Check V1.1 (`TEST_RESULTS.md`)

**Environnement vérifié :**
- RimWorld `1.7.5041 rev1065` (moteur **Waylith / Vulkan**, runtime `.NET 10.0`)
- Identifiant du mod : **`Laurient.SpoilCheck`** (API / ABI publique **v1.2**, rétrocompatible v1.0 et v1.1)
- Dépendances : `Ludeon.RimWorld` (Core) + `brrainz.harmony` (aucun DLC requis)
- Automation & inspection : **GABS** (profil isolé `spoilcheck-test` avec `-savedatafolder=F:\Jeux\rimMods\SpoilCheck\.testdata`) + **RimBridgeServer** (`brrainz.rimbridgeserver`)
- Mods testés : `Laurient.SpoilCheck`, `SpoilCheckDemoAlpha`, `SpoilCheckDemoBeta`, `SpoilCheckDemoSynergy`, `MinimalIntegration`, ainsi que le test de conformité compile-time `Tests/PublicBridgeDocConformance` et le mod boîte noire indépendant (`BlackBoxMod`). Aucun GeMiniMod existant n'a été modifié.

---

## 1. Synthèse de la campagne V1.1 (API / ABI v1.2)

| ID | Volet / Scénario V1.1 | Statut | Preuve / Vérification exécutée |
|---|---|---|---|
| **T9 (v1.2)** | Conformité compile-time du pont public `SpoilCheckBridge.cs` v1.2 + zéro ambiguïté `CS0121` | **PASS** | `Tests/PublicBridgeDocConformance` (`<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`, zéro référence à `SpoilCheck.dll`) : compile avec `0 erreur / 0 avertissement` tous les appels v1.0/v1.1 (positionnels, facultatifs, nommés, délégués typés) ainsi que l'ensemble des nouvelles signatures v1.2 (`BridgeFloatOptionFormat`, `BridgeIntOptionFormat`, `SetUnlocked*`, `ResetUnlocked*`, migration volontaire, `AnyRequiredMods`, `PrerequisiteFlags`, `SubscribeBridgeReady`, diagnostics d'opportunités, `BridgeVersion`). |
| **V1.1-A** | Fréquence globale des guides universels (`0 %`–`500 %`), exclusivité/déduplication, zéro dérive, 50 000 tirages Core | **PASS** (15/15) | Suite QA in-game `Actions\V1.1-A` : exactement `3` entrées probabilité + `2` entrées pondérées capturées ; conteneur externe `Reward_ItemsStandard` inchangé (`1 == 1`) ; guide déjà posé intact à `0 %` ; zéro dérive après cycles `100 → 500 → 25 → 0 → 100` ; monotonicité stricte `0 % < 25 % < 100 % < 200 % < 500 %` sur les 5 tables Core (`N = 2000` par palier, voir tableau §2). |
| **T11 (V1.1-B)** | Options secrètes v1.2 : préréglages sur options déverrouillées, réinitialisation par mod, bornes/pas, 4 modes de formatage, migration autonome volontaire | **PASS** (15/15) | Suite QA in-game `Actions\V1.1-BC` : refus strict de `SetUnlocked*` et `ResetUnlockedOption` sur option verrouillée ; rejet mauvais type / `NaN` / `Infinity` ; clamp min/max et arrondi au pas (`MidpointRounding.AwayFromZero` : `0.23 → 0.25`, `7 → 8`, `15 → 16`) ; `ResetUnlockedOptionsForMod` réinitialise exactement 4 options déverrouillées sans toucher à la 5e verrouillée ; bandeau sobre sur personnalisations autonomes verrouillées ; refus d'import sur option verrouillée ; import groupé de 2 options déverrouillées sans toucher au profil Global ; vérification des 4 modes `Raw`, `PercentRatio`, `PercentDirect`, `Multiplier`. |
| **T12 (V1.1-C)** | `<AnyRequiredMods>`, `<PrerequisiteFlags>`, exclusion/restauration d'historique et diagnostics d'opportunités | **PASS** (8/8) | Suite QA in-game `Actions\V1.1-BC` : `AnyRequiredMods` actif avec 1/2 mod présent, exclu de la progression avec 0/2 mod, logique OU préservée pour les `Interaction` ; retour d'une dépendance restaure l'état `Discovered` ; `PrerequisiteFlags(CustomPredicate=false)` bloque `AnyOf(ColonistInvolved)` avec `0` lettre d'occasion manquée ; `PrerequisiteFlags(CustomPredicate=true)` non observé émet `1` lettre ; `PrerequisiteFlags` + `AnyOf(ColonistInvolved)` valide hors écran ; `GetActiveOpportunityCount` / `GetActiveOpportunitySecretIds` exacts (`0 → 2 → 0`). |
| **T13 (V1.1-D)** | `SpoilCheckTextGen v1.1.0` : cases `[x]`, `<details>`, stats, `<Metadata>`, exclusion `<DevNotes>`, build communautaire | **PASS** | Vérification offline sur `DemoAlpha` : cases `[x]` préservées par ID stable lors de la régénération (`1 / 4` conservé) ; blocs `<details>` dans `02` et `03` ; `01-DECOUVERTE.md` strictement non révélateur ; zéro fuite `<DevNotes>` ou `<Metadata>` dans `Keyed` XML et `SpoilCheckManifest.g.cs` ; compilation communautaire `-p:SpoilCheckSkipCodeGen=true` réussie (`0 erreur / 0 avertissement`). |
| **T14 (V1.1-G)** | Gestionnaire de compatibilité tiers : endpoint permanent indépendant du majeur, scanner hérité v1.0/v1.1, notification regroupée persistante, confidentialité | **PASS** (10/10) | Suite QA in-game `Actions\V1.1-G` : 4 intégrations v1.2 actives détectées `Compatible` avec `0` faux avertissement ; ponts hérités v1.0 et v1.1 classés `Compatible` (jamais signalés incompatibles) ; majeur `2` recommande `UpdateSpoilCheck`, majeur `0` recommande `ContactModAuthor` ; notification regroupée unique pour les 2 mods incompatibles ; mémorisation cross-session via `DismissedCompatWarningKeys` par `(packageId, versions)` puis ré-affichage dès changement de version ; export presse-papiers technique vérifié sans aucun ID ni texte de secret. |
| **V1.1-F (Cross-ABI)** | Matrice inter-versions (pont v1.0/v1.1/v1.2 ↔ hôtes v1.0/v1.1/v1.2) & dégradation sûre | **PASS** (10/10) | Suite QA in-game `Actions\8. Verify Cross-Version Bridge Matrix (V1.1-F)` : `SubscribeBridgeReady` déclenché immédiatement sur hôte v1.2 ; les 19 points d'entrée v1.0 intacts sur `SpoilCheckAbiV1 v1.2` ; pont v1.2 contre hôtes simulés v1.0 et v1.1 enregistre normalement les secrets compatibles, **refuse proprement** (sans enregistrement silencieux) tout secret utilisant `AnyRequiredMods` ou `PrerequisiteFlags`, et dégrade sans exception les méthodes additives v1.2 (`false` / `0`). |
| **Configuration mods** | Tri et dépendances sous `Laurient.SpoilCheck` | **PASS** | `rimworld/get_mod_configuration_status` : `Laurient.SpoilCheck` chargé en position 3 avant les 4 mods compatibles (`configurationIssueCount: 0`, `orderingIssueCount: 0`, `unsatisfiedDependencyCount: 0`, `versionWarningCount: 0`). |

---

## 2. Vérification statistique de la fréquence des guides universels (Volet A)

`N = 2 000` tirages indépendants par palier × 5 paliers × 5 tables Core = **50 000 tirages** exécutés en jeu dans `Actions\V1.1-A` :

| Table Core (`ThingSetMakerDef`) | Type | `0 %` | `25 %` | `100 %` (défaut) | `200 %` | `500 %` | Monotonicité |
|---|---|---|---|---|---|---|---|
| `MapGen_AncientTempleContents` | Probabilité (`0.25`) | `0` (`0,0 %`) | `145` (`7,3 %`) | `504` (`25,2 %`) | `988` (`49,4 %`) | `2000` (`100,0 %`) | **PASS** |
| `MapGen_DefaultStockpile` | Probabilité (`0.18`) | `0` (`0,0 %`) | `43` (`2,2 %`) | `189` (`9,5 %`) | `359` (`18,0 %`) | `894` (`44,7 %`) | **PASS** |
| `MapGen_PrisonCellStockpile` | Probabilité (`0.12`) | `0` (`0,0 %`) | `30` (`1,5 %`) | `102` (`5,1 %`) | `233` (`11,7 %`) | `593` (`29,7 %`) | **PASS** |
| `MapGen_AncientComplexRoomLoot_Default` | Poids relatif (`0.35`) | `0` (`0,0 %`) | `22` (`1,1 %`) | `89` (`4,5 %`) | `158` (`7,9 %`) | `340` (`17,0 %`) | **PASS** |
| `Reward_ItemsStandard` | Poids relatif (`0.80`)* | `0` (`0,0 %`) | `33` (`1,7 %`) | `134` (`6,7 %`) | `234` (`11,7 %`) | `490` (`24,5 %`) | **PASS** |

*\*Note méthodologique sur `Reward_ItemsStandard`* : dans RimWorld vanilla, `ThingSetMaker_Sum` passe `totalMarketValueRange.min = 0` à son premier enfant `ThingSetMaker_RandomOption` (car un second bloc filler existe pour `> 5500$`). Or `ThingSetMaker_MarketValue` met en cache un champ interne `nextSeed` qui n'est incrémenté qu'au succès de `Generate()`. Lors d'une boucle synthétique massive de 10 000 tirages consécutifs avec budget fixe, chaque option vanilla finit par tomber sur un seed tirant une valeur inférieure au prix minimal d'objet et reste bloquée. Le harnais QA `V1.1-A` incrémente donc `nextSeed` sur les `ThingSetMaker_MarketValue` enfants entre deux tirages synthétiques (sans modifier le comportement vanilla en production), confirmant la distribution théorique attendue (`0 % → 1,7 % → 6,7 % → 11,7 % → 24,5 %`).

---

## 3. Non-régression complète V1.0 / V1.0.1 / V1.0.2 réexécutée sur V1.1

Toutes les suites de non-régression ont été réexécutées en jeu sur la build finale V1.1 (`RimWorld 1.7.5041 rev1065`) :

| Suite | Résultat sur V1.1 | Détails clés |
|---|---|---|
| `SC01-SC08` (`Actions\SC01-SC05`) | **PASS (25/25)** | Zéro effet de bord `MapComponentUpdate` (`before=5855, after=5855`), anti-récursion photo, prérequis non visuels SC-03, `Attentive` continu + cumulatif SC-04, durée minimale `Attentive` SC-08 (4/4), capture hors écran sur 2e carte `Map_1` (`1,44 Mo`), fermeture viseur au changement de carte et `EnablePhotoCapture = false`. |
| `SC-02` Benchmark `100 000` appels | **PASS** | `17.21 ms`, `assemblyScansBefore=1, assemblyScansAfter=1, extraScans=0`. |
| `SC-05 / SC-06` Sonde ABI Major=2 | **PASS** | `Major=2 -> IncompatibleVersion`, `MissingHandshake -> IncompatibleVersion`, `ConfigureSecretAttentiveMode=True`. |
| `T2` Guides & anti-spoiler | **PASS (15/15)** | Vérifié complet (les 3 assertions de rencontre post-spoiler nécessitant l'absence de fenêtre dialog ont été reconfirmées immédiatement après fermeture de `EditWindow_Log`, confirmant également l'idempotence `SpoilCheck_GuideError_AlreadyUnlocked`). |
| `T3` Options & copie profils | **PASS (9/9)** | Verrou multi-secrets, décompte sans doublons, préservation `Spoiled!` / `Discovered` dans les deux sens, zéro transfert implicite des options. |
| `T4` Cancel, simultanées, 4 sournoiseries | **PASS (11/11)** | `CancelOpportunity` (0 lettre), simultanées (0 lettre prématurée), 4 niveaux de sournoiserie avec position passée figée `(235, 0, 235)`. |
| `T5` Photo fallback, reprise & stats disque | **PASS (4/4)** | Échec simulé sans exception, reprise ouverte uniquement pendant l'occasion initiale puis verrouillée à fermeture, `PhotoDiskStats` exact (`51 photo(s), 67.91 MB`). |
| `T6` Interactions & doublons | **PASS (5/5)** | Rejet doublon sans écrasement, interaction partagée sans dilution de la collection principale (`4` secrets Alpha, `5` visibles avec interaction). |
| Compilation complète Release | **PASS (8/8 projets)** | `SpoilCheck`, `SpoilCheckTextGen`, `DemoAlpha`, `DemoBeta`, `DemoSynergy`, `MinimalIntegration`, `PublicBridgeDocConformance`, `_scratch/BlackBoxMod` : `0 erreur / 0 avertissement`. |

---

## 4. Observations visuelles vérifiées

1. **Paramètres de Spoil Check V1.1 (`qa_v11_settings_compat.png`)** :
   - Défilement vertical dynamique corrigé (`Listing_Standard` sur hauteur interne libre `100000f`, `contentH=960, maxY=376`, zéro repliement en seconde colonne hors écran).
   - Curseur **Universal field guides — Loot spawn frequency** (`0 %`–`500 %`, défaut `100 %`) visible et fonctionnel avec description claire (effets immédiats sur les futurs butins, guides existants inchangés).
   - Section **Mod compatibility** affichant les 4 intégrations actives (`Demo Alpha`, `Demo Beta`, `Demo Synergy`, `Minimal Integration`) avec nom, `packageId`, version du pont (`1.2`), API requise (`1.0`), statut `Compatible` en vert, et bouton fonctionnel **Copy technical diagnostic**.
2. **Captures photo Waylith & interface principale (V1.0–V1.1)** :
   - Captures 960×540 + 320×180 propres (orientation droite, shaders Waylith `MoteGlow`, zéro UI/noms/sélections, hors écran et 2e carte `Map_1`), interface 3 colonnes vanilla à `UIScale 1.0×` et `1.25×`, menu principal FR/EN.

---

## 5. Limites techniques connues et points non vérifiés automatiquement (V1.1)

- **Détection des anciens ponts v1.0/v1.1 sans endpoint de signalement** : `ModCompatibilityManager` inspecte par réflexion les types `SpoilCheck.Bridge.SpoilCheckBridge` dans les assemblies des mods actifs. Un mod antérieur qui aurait renommé la classe/le namespace du pont, obfusqué son assembly ou appelé `SpoilCheckAbiV1` sans `SpoilCheckBridge` ne peut pas être détecté passivement par ce scanner hérité (doc FR/EN mise à jour).
- **Absence de Spoil Check** : lorsqu'aucune instance de `Laurient.SpoilCheck` n'est active, aucun code de `ModCompatibilityManager` ne s'exécute et le pont côté mod passe en `NotInstalled` sans avertissement ni fenêtre.
- **Sondes inter-versions `v1.0` / `v1.1` / `Major=2` en mémoire** : vérifiées contre des types ABI simulés (`MockAbiV10Host`, `MockAbiV11Host`, `MockIncompatibleAbiV2`, `MockMissingHandshakeAbi`) dans le processus RimWorld réel, sans charger plusieurs DLL `SpoilCheck.dll` concurrentes.
- **Effets visuels tiers hors `Thing`/`Fleck`/`MapDrawer`** : depuis SC-01, `MapComponentUpdate()` n'est plus appelé lors d'une photo ; les shaders personnalisés de `MapComponent` doivent passer par `RegisterPhotoVisualDrawer(modPackageId, Action<Map, CellRect>)`.
- **Lecture audio physique** : `volumeMaster` est à `0` dans le profil automatisé ; les `SoundDef` sont chargés sans erreur mais non écoutés physiquement.
- **Suppression manuelle des photos orphelines** : aucune suppression automatique en V1/V1.1 ; le bouton d'ouverture du dossier dans les paramètres permet la gestion manuelle.
