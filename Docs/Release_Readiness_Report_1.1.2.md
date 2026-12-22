# Rapport final de préparation à la publication — Spoil Check V1.1.2 (API v1.2)

**Date :** 22 décembre 2026  
**Version publiable :** `V1.1.2` (API / ABI publique strictement conservée en `v1.2`)  
**Cible validée :** RimWorld `1.7.5041 rev1065` (`.NET 10.0` / Waylith), Core + Harmony (`brrainz.harmony`), aucun DLC obligatoire  
**PackageId :** `Laurient.SpoilCheck`  
**Licence :** MIT (`LICENSE`)

---

## 1. Synthèse de la stabilisation (gel fonctionnel respecté)

Aucune nouvelle fonctionnalité n'a été ajoutée et aucun GeMiniMod existant n'a été modifié. Seuls **deux correctifs bloquants ciblés** ont été intégrés, justifiant le passage de `V1.1.1` à **`V1.1.2`** (API conservée en `v1.2`) :

1. **Protection anti-spoiler par défaut de l'interface principale (`MainTabWindow_SpoilCheck.cs`)** :
   - Sélection par défaut du filtre existant **`Découvert`** (`SecretDisplayState.Discovered`) — aucun nouveau filtre ajouté.
   - Masquage des catégories vides, des mods sans découverte et des dénominateurs `/total` de secrets cachés dès que le filtre n'est ni *Tous les états* ni *Caché*.
   - Ouverture ciblée depuis une lettre (`FocusSecret`) basculant strictement sur le filtre d'état non caché du secret concerné (ex. *Spoiled ! et rencontré*), sans jamais basculer automatiquement sur *Tous les états* ni exposer d'autres secrets cachés.
   - Messages d'état vide distincts et non révélateurs (absence de mod compatible vs aucune découverte pour le moment).
2. **Garde `Current.Game != null` sur `EndSession` au menu principal (`SpoilCheckTestSessionManager.cs`)** :
   - Anomalie détectée lors du test en jeu du binaire `Release` final : l'appel de `spoilcheck/end_test_session` sur l'écran titre (`Entry`) levait une `NullReferenceException` dans `Verse.Find.get_LetterStack()`. Corrigé aux deux points d'accès (`PurgePersistedTestLettersFromLetterStack` et `PerformSandboxCleanupOnMainThread`) et revalidé avec succès sur l'écran titre.

---

## 2. Inventaire des livrables produits

| Livrable | Emplacement | État |
|---|---|---|
| Paquet distribuable propre | `dist/SpoilCheck/` et `dist/SpoilCheck-1.1.2.zip` (61 fichiers, 1 315,3 Ko) | Validé |
| Script de packaging reproductible + audit auto | `Tools/BuildReleasePackage.ps1` | Validé |
| Licence MIT | `LICENSE` | Validé |
| Vignette Steam Workshop | `About/Preview.png` (`1024×576` RGB PNG, 923,8 Ko < 1 Mo) | Validé |
| Icône dédiée paramètres / gestionnaire de mods | `About/ModIcon.png` (`128×128` RGBA PNG transparent, 20,6 Ko) | Validé |
| Captures d'écran promotionnelles (6 PNG, DevMode OFF, mods démo uniquement) | `Docs/promo_1.1.2/01..06_*.png` | Validé |
| Descriptions Steam Workshop FR & EN | `Docs/Steam_Workshop_Description_1.1.2.md` | Prêt (URL GitHub à confirmer) |
| Guide humain de publication | `Docs/Publication_Guide_1.1.2.md` | Validé |
| Documentation publique FR/EN synchronisée | `README.md`, `Docs/fr/*.md`, `Docs/en/*.md` | Validé |
| Journal de validation finale | `TEST_RESULTS.md` | Validé |

### Aperçu des captures promotionnelles (`Docs/promo_1.1.2/`)

1. `01_main_ui_discoveries.png` — Interface principale sur le filtre *Découverts* par défaut (`Discovered: 3`, sans `/total`, Polaroid souvenir, guides accessibles, pastille `3`).
2. `02_polaroid_memory.png` — Visionneuse Polaroid souvenir agrandie 16:9.
3. `03_hidden_secret_and_hints.png` — Secret caché dans *Tous les états* avec bouton *Unlock hint with Field Guide (2 available)* et confirmation anti-spoiler.
4. `04_secret_options_unlock.png` — Options secrètes de Demo Alpha : curseur débloqué + ligne verrouillée anonymisée + révélation groupée.
5. `05_settings_and_compat.png` — Paramètres de Spoil Check : fréquence des guides, tests automatisés et diagnostic de compatibilité des 3 mods de démonstration.
6. `06_spoiler_alert_dev.png` — Écran `SPOILER ALERT` temps réel destiné aux développeurs et agents IA.

---

## 3. Synthèse de la validation sur le paquet distribuable réel

Tous les tests finaux ont été exécutés directement sur le contenu extrait de **`dist/SpoilCheck-1.1.2.zip`**, sans jamais tuer de processus RimWorld et avec zéro plantage :

- **Audit statique automatisé du paquet** : **PASS** — 61 fichiers, 0 dossier exclu (`DemoMods`, `Examples`, `Tests`, `Tools`, `bin`, `obj`, `.testdata`), 0 `.pdb`, 0 copie de `RimBridgeServer.Sdk.dll`, 0 chemin machine local (`F:\`, `C:\Users\`), 0 symbole QA (`SpoilCheckDebugTestRunner`, `RunV12_AntiSpoilerTestingSuite`, `Trigger30FictionalDiscoveriesForQA`) dans `1.7/Assemblies/SpoilCheck.dll`, 0 lien Markdown relatif cassé, compilation isolée de `dist/SpoilCheck/Source/SpoilCheck/SpoilCheck.csproj` (`0 avertissement, 0 erreur`).
- **Démarrage autonome sans GABS ni RimBridgeServer ni mod compatible** : **PASS** — `Player.log` (`2026-12-22 19:29:40`) confirme `[SpoilCheck] Initialized API v1.2 for RimWorld 1.7 / Waylith.`, **0 erreur, 0 avertissement**, création propre de `GlobalProfile.xml` et `Photos/`, sortie propre par fermeture de fenêtre.
- **Installation isolée sans mod compatible (avec GABS)** : **PASS** — les 5 outils `spoilcheck/*` du compagnon `SpoilCheck.BridgeTools.dll` fonctionnent avec le binaire `Release` final (y compris `begin_test_session` et `end_test_session` au menu principal et en jeu), 0 action `SpoilCheck QA` exposée, 17 réglages par défaut vérifiés, onglet principal sur *Découverts* avec message vide propre sans fuite.
- **Partie neuve, sauvegarde et rechargement après redémarrage complet (mode Normal, secrets fictifs)** : **PASS** — 0 fuite avant découverte malgré 7 secrets cachés actifs (`Discovered: 0`, aucune catégorie vide), 3 découvertes naturelles (`demo.alpha.glowing_cap`, `demo.alpha.spore_burst`, `demo.synergy.luminescent_rust`) avec 3 Polaroids 960×540 + vignettes 320×180 persistés intégralement après sauvegarde `ReleaseV112_PersistTest.rws`, arrêt complet du jeu, redémarrage avec `devMode=False` et rechargement.
- **Isolation Local / Global** : **PASS** — après 3 découvertes dans la colonie locale, `GlobalProfile.xml` conserve `<records />` et `<optionValues />` vides.
- **Compatibilité des anciens bridges & T9** : **PASS** — matrice cross-ABI `10/10 PASS` (v1.0, v1.1, v1.2) + sonde `Major=2` & `SC-06` `PASS` sur le binaire `Release` final + `Tests/PublicBridgeDocConformance` (`TreatWarningsAsErrors=true`) `0 erreur, 0 avertissement`.

---

## 4. Limitations connues et points d'attention restants

1. **URL publique GitHub à renseigner avant publication** : le dépôt Forgejo local n'exposant pas l'URL exacte du miroir GitHub public, un marqueur explicite `https://github.com/<GITHUB_ACCOUNT>/SpoilCheck` figure dans `Docs/Steam_Workshop_Description_1.1.2.md` et `Docs/Publication_Guide_1.1.2.md` ; il devra être remplacé par l'URL vérifiée avant le copier-coller sur Steam Workshop (et éventuellement ajouté dans `<url>` de `About/About.xml`).
2. **Découvertes rétroactives et désinstallation en cours de partie** : documenter (déjà présent dans `README.md` et `Docs/*/Advanced_And_Migration.md`) que Spoil Check ne valide pas rétroactivement les événements survenus avant son installation, et qu'une sauvegarde réenregistrée après désinstallation de Spoil Check perd son profil local (le profil global et les photos sur disque restent conservés).
3. **Isolation des tests automatisés** : `SecretTesting` isole les profils et photographies de Spoil Check, mais ne peut pas annuler les modifications de simulation RimWorld (colons, guides consommés, effets gameplay) ; des sauvegardes dédiées aux tests restent obligatoires.
4. **Hors périmètre V1 (conservé pour versions ultérieures)** : profils globaux multiples, synchronisation automatique, carnets à indices aléatoires, photo favorite, albums, tableaux décoratifs et suppression automatique des photos orphelines.
5. **Action humaine finale** : aucun `git push`, aucun tag poussé et aucun upload Steam Workshop n'ont été exécutés ; la publication reste entièrement sous contrôle humain via [Docs/Publication_Guide_1.1.2.md](Publication_Guide_1.1.2.md).
