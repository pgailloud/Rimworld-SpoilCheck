# Guide de publication — Spoil Check V1.1.2 (API v1.2)

Ce document décrit la procédure manuelle complète pour publier la première version publique de **Spoil Check (`V1.1.2`)** (distribution joueur allégée de 20 fichiers + archive indépendante des 3 démonstrations de 15 fichiers + ressources développeurs sur GitHub).

Aucune publication externe, aucun `git push`, aucun tag et aucune GitHub Release n'ont été exécutés automatiquement.

---

## 1. Archives finales prêtes à publier

| Archive | Chemin exact | Fichiers | Taille | Empreinte SHA-256 |
|---|---|---|---|---|
| **Mod principal joueur (Workshop + manuel)** | `F:\Jeux\rimMods\SpoilCheck\dist\SpoilCheck-1.1.2.zip` | `20` | `1 183 844` octets (`1 156,1 Ko`) | `7C06A15212471B9B5D0B532905E84C51827C25380F5EBB80A727E958C0CDE20F` |
| **Mods de démonstration (indépendant)** | `F:\Jeux\rimMods\SpoilCheck\dist\SpoilCheck-DemoMods-1.1.2.zip` | `15` | `71 524` octets (`69,8 Ko`) | `4F8C31F386EA9E02B9D38AB519ABF9AF445C6025DBBFBBACFB25FD2939CF6E7C` |

### Arborescence définitive du paquet joueur (`dist/SpoilCheck/` — 20 fichiers)

```text
SpoilCheck/
├── About/
│   ├── About.xml
│   ├── ModIcon.png
│   └── Preview.png
├── 1.7/
│   ├── Assemblies/
│   │   └── SpoilCheck.dll
│   ├── BridgeTools/
│   │   └── SpoilCheck.BridgeTools.dll
│   ├── Defs/
│   │   ├── LetterDefs/LetterDefs_SpoilCheck.xml
│   │   ├── MainButtonDefs/MainButtons_SpoilCheck.xml
│   │   ├── SoundDefs/SoundDefs_SpoilCheck.xml
│   │   └── ThingDefs_Items/Items_UniversalGuide.xml
│   ├── Languages/
│   │   ├── English/Keyed/SpoilCheck_Keys.xml
│   │   └── French/
│   │       ├── DefInjected/MainButtonDef/MainButtons_SpoilCheck.xml
│   │       ├── DefInjected/ThingDef/Items_UniversalGuide.xml
│   │       └── Keyed/SpoilCheck_Keys.xml
│   ├── Patches/
│   │   └── Patch_UniversalGuideLoot.xml
│   ├── Sounds/SpoilCheck/
│   │   ├── SpoilCheck_PaperSlide.wav
│   │   └── SpoilCheck_Shutter.wav
│   └── Textures/Things/Item/UniversalGuide/
│       └── UniversalGuide.png
├── LoadFolders.xml
├── LICENSE
└── README.md   (copié depuis Docs/Distribution/README_Player.md)
```

*(Exclus du paquet joueur et hébergés séparément sur GitHub : `Source/`, `PublicBridge/`, `Docs/`, `DemoMods/`, `Examples/`, `Tests/`, `Tools/`, `Spoilers/`, `*.pdb`, `bin/`, `obj/`.)*

### Arborescence définitive de l'archive des démonstrations (`dist/SpoilCheck-DemoMods/` — 15 fichiers)

```text
SpoilCheckDemoAlpha/
├── About/About.xml
├── LoadFolders.xml
└── 1.7/
    ├── Assemblies/SpoilCheckDemoAlpha.dll
    └── Languages/{English,French}/Keyed/DemoAlpha_SpoilCheck_Generated.xml
SpoilCheckDemoBeta/
├── About/About.xml
├── LoadFolders.xml
└── 1.7/
    ├── Assemblies/SpoilCheckDemoBeta.dll
    └── Languages/{English,French}/Keyed/DemoBeta_SpoilCheck_Generated.xml
SpoilCheckDemoSynergy/
├── About/About.xml
├── LoadFolders.xml
└── 1.7/
    ├── Assemblies/SpoilCheckDemoSynergy.dll
    └── Languages/{English,French}/Keyed/DemoSynergy_SpoilCheck_Generated.xml
```

Pour régénérer les deux archives et exécuter l'audit complet pré-ZIP et **post-ZIP** (intégrité, arborescence, égalité SHA-256 fichier par fichier, XML, liens et hygiène binaire ASCII/UTF-16) :

```powershell
pwsh -NoProfile -ExecutionPolicy Bypass -File Tools/BuildReleasePackage.ps1 -RimWorldDir "C:\chemin\vers\RimWorld"
```

---

## 2. Checklist humaine de publication (ordre recommandé)

Toutes les opérations externes ci-dessous restent sous le contrôle exclusif du propriétaire du dépôt :

1. **Vérification des modifications locales** :
   ```powershell
   git status
   git log --oneline -n 10
   ```
2. **Publication des modifications sur Forgejo par le propriétaire** (sans modifier la configuration du miroir) :
   ```powershell
   git push origin main
   ```
3. **Vérification de la synchronisation du miroir GitHub** :
   - Ouvrir `https://github.com/pgailloud/Rimworld-SpoilCheck` et confirmer la présence du dernier commit local sur `main`.
4. **Vérification de l'accessibilité publique (HTTP `200`) des nouveaux fichiers et liens** :
   - `https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/LICENSE`
   - `https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/README.md`
   - `https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/Docs/Distribution/README_Player.md`
   - `https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/Docs/fr/DemoMods.md`
   - `https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/Docs/en/DemoMods.md`
   - `https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/Docs/fr/QuickStart.md`
   - `https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/Docs/en/QuickStart.md`
   - `https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/Docs/fr/API_Reference.md`
   - `https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/Docs/en/API_Reference.md`
   - `https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/DemoMods`
   - `https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Source`
   - `https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/PublicBridge`
   - `https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/PublicBridge/SpoilCheckBridge.cs`
   - `https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Examples/MinimalIntegration`
   - `https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Tools/SpoilCheckTextGen`
   - `https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Tests/PublicBridgeDocConformance`
   - `https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/TEST_RESULTS.md`
5. **Création de la version Git identifiée et de la GitHub Release `v1.1.2` par le propriétaire** :
   - Créer et pousser le tag annoté :
     ```powershell
     git tag -a v1.1.2 -m "Spoil Check V1.1.2 — First public release (API v1.2)"
     git push origin v1.1.2
     ```
   - Après synchronisation du tag sur GitHub, ouvrir `https://github.com/pgailloud/Rimworld-SpoilCheck/releases/new`, sélectionner **`v1.1.2`**, saisir le titre `Spoil Check v1.1.2 (RimWorld 1.7 / API v1.2)` et coller les notes de publication ci-dessous (§3).
6. **Ajout des deux archives de distribution** à la GitHub Release :
   - `dist/SpoilCheck-1.1.2.zip` (`20` fichiers — paquet joueur)
   - `dist/SpoilCheck-DemoMods-1.1.2.zip` (`15` fichiers — 3 mods de démonstration précompilés)
   - *(GitHub joint automatiquement les archives de sources `Source code (zip)` et `Source code (tar.gz)`.)*
7. **Vérification des téléchargements publics** :
   - Télécharger les deux ZIP depuis la GitHub Release publiée, vérifier leurs empreintes SHA-256 et leur extraction propre.
8. **Publication sur le Steam Workshop** (procédure détaillée en §4 ci-dessous).

---

## 3. Notes de publication GitHub (`v1.1.2`)

### English Release Notes

```markdown
## Spoil Check v1.1.2 — First Public Release (RimWorld 1.7 / API v1.2)

**Spoil Check** is an optional cross-mod discovery framework for **RimWorld 1.7** (Core + Harmony only, no DLC required). It lets compatible mods make their hidden surprises, rare exploits, and cross-mod interactions browsable in-game while preserving natural discovery and Polaroid first-discovery souvenirs.

> **Framework notice:** Spoil Check requires compatible mods to display discoveries. It does not automatically generate secrets for unrelated mods.

### Downloads
- **`SpoilCheck-1.1.2.zip`** — Streamlined player package (`20` runtime files; extract `SpoilCheck/` into `RimWorld/Mods/`). Developer resources (`Source/`, `PublicBridge/`, `Docs/`, examples, and text generator) are hosted separately in this GitHub repository under the MIT License.
- **`SpoilCheck-DemoMods-1.1.2.zip`** — Optional standalone archive containing the three pre-compiled fictional demo mods (`SpoilCheckDemoAlpha`, `SpoilCheckDemoBeta`, `SpoilCheckDemoSynergy`) to try the framework safely without spoiling real mods. Extract the three folders into `RimWorld/Mods/`.

### Highlights
- **Spoiler-free by default:** Opens on the **Discovered** filter, hides empty categories and hidden-secret totals, and resets view state cleanly on colony/profile/test context changes.
- **Natural discoveries & 16:9 Polaroid souvenirs:** Automatic shader-preserving first-discovery photography (including while paused) with a skippable Polaroid animation and external photo storage.
- **Universal Field Guides:** Core loot-only consumable item (spawn rate configurable 0%–500%) to unlock hints legitimately without losing your natural Polaroid.
- **Isolated Local & Global profiles + per-profile secret mod options:** Manual bidirectional copy with conflict preview; locked secret options stay at their mod defaults during simulation.
- **Zero-reference API v1.2 (backwards compatible with v1.0 / v1.1 bridges):** Drop-in `PublicBridge/SpoilCheckBridge.cs` (embed a copy in your mod repository; never reference a Steam Workshop folder), built-in Mod Compatibility diagnostics, shared manifest generator (`Tools/SpoilCheckTextGen`), bilingual docs (`Docs/en/`, `Docs/fr/`), and optional GABS/RimBridgeServer anti-spoiler testing companion (`1.7/BridgeTools/SpoilCheck.BridgeTools.dll`).

### Checksums (SHA-256)
- `SpoilCheck-1.1.2.zip`: `7C06A15212471B9B5D0B532905E84C51827C25380F5EBB80A727E958C0CDE20F`
- `SpoilCheck-DemoMods-1.1.2.zip`: `4F8C31F386EA9E02B9D38AB519ABF9AF445C6025DBBFBBACFB25FD2939CF6E7C`

### Development Transparency & License
Human-designed and human-directed by **Laurient**, developed with the assistance of AI tools for code implementation, documentation, testing, and technical reviews. Released under the **MIT License**.
```

### Notes de publication GitHub (Français)

```markdown
## Spoil Check v1.1.2 — Première publication publique (RimWorld 1.7 / API v1.2)

**Spoil Check** est un mod facultatif et un framework ouvert pour **RimWorld 1.7** (Core + Harmony uniquement, aucun DLC requis). Il permet aux mods compatibles de rendre leurs surprises cachées, exploits rares et interactions inter-mods consultables en jeu tout en préservant la découverte naturelle et les souvenirs Polaroid.

> **Remarque :** Spoil Check est un framework qui nécessite des mods compatibles pour proposer des découvertes. Il ne génère pas automatiquement de secrets pour les mods qui ne l'intègrent pas.

### Téléchargements
- **`SpoilCheck-1.1.2.zip`** — Paquet joueur allégé (`20` fichiers d'exécution ; extraire `SpoilCheck/` dans `RimWorld/Mods/`). Les ressources de développement (`Source/`, `PublicBridge/`, `Docs/`, exemples et générateur) sont hébergées séparément sur ce dépôt GitHub sous licence MIT.
- **`SpoilCheck-DemoMods-1.1.2.zip`** — Archive indépendante facultative contenant les trois mods de démonstration fictifs précompilés (`SpoilCheckDemoAlpha`, `SpoilCheckDemoBeta`, `SpoilCheckDemoSynergy`) pour essayer le framework sans gâcher les vrais mods. Extraire les trois dossiers dans `RimWorld/Mods/`.

### Points forts
- **Anti-spoiler par défaut :** s'ouvre sur le filtre **Découvert**, masque les catégories vides et les totaux cachés, et réinitialise proprement l'état de consultation lors de tout changement de colonie, de profil ou de session de test.
- **Découvertes naturelles et Polaroids 16:9 :** capture photographique automatique préservant les shaders Waylith (y compris en pause), animation Polaroid désactivable et stockage des photos hors des sauvegardes.
- **Guides universels :** objet consommable obtenu exclusivement en butin Core (fréquence réglable de 0 % à 500 %) pour débloquer légitimement un indice tout en gardant le droit au Polaroid.
- **Profils local et global isolés + options secrètes par profil :** copie bidirectionnelle manuelle avec aperçu ; les options verrouillées conservent strictement la valeur par défaut du mod en simulation.
- **API v1.2 sans référence DLL (rétrocompatible v1.0 / v1.1) :** pont autonome `PublicBridge/SpoilCheckBridge.cs` (à copier dans le dépôt de votre mod, sans jamais référencer un dossier Steam Workshop), diagnostic de compatibilité intégré, générateur de manifestes (`Tools/SpoilCheckTextGen`), documentation bilingue (`Docs/fr/`, `Docs/en/`) et compagnon facultatif GABS/RimBridgeServer (`1.7/BridgeTools/SpoilCheck.BridgeTools.dll`).

### Empreintes (SHA-256)
- `SpoilCheck-1.1.2.zip` : `7C06A15212471B9B5D0B532905E84C51827C25380F5EBB80A727E958C0CDE20F`
- `SpoilCheck-DemoMods-1.1.2.zip` : `4F8C31F386EA9E02B9D38AB519ABF9AF445C6025DBBFBBACFB25FD2939CF6E7C`

### Transparence & licence
Projet conçu et dirigé par **Laurient**, développé avec l'assistance d'outils d'intelligence artificielle pour l'implémentation du code, la documentation, les tests et les revues techniques. Publié sous **licence MIT**.
```

---

## 4. Publication manuelle sur le Steam Workshop (étape 8)

1. Utiliser exclusivement le dossier joueur propre **`dist/SpoilCheck/`** (`20` fichiers, identique au contenu de `dist/SpoilCheck-1.1.2.zip` — **ne pas** uploader le dépôt complet contenant `Source/`, `PublicBridge/` ou `Docs/`).
2. Lancer RimWorld 1.7 (DevMode activé uniquement pour l'écran d'upload) :
   - Ouvrir **Mods** → sélectionner **Spoil Check** → cliquer **Upload to Steam Workshop**.
   - Vérifier l'affichage de `About/Preview.png` (`1024×576`, `923,8 Ko < 1 Mo`) et de `About/ModIcon.png` (`128×128`).
3. Configurer la page Steam Workshop :
   - **Objets requis (*Required Items*)** : ajouter uniquement **Harmony** (`2009463077`). Ne marquer aucun DLC ni RimBridgeServer comme requis.
   - **Tags / Catégories** : `1.7`, `Mod`, `Utility` / `UI` / `Framework`.
   - **Descriptions prêtes à copier** : [Docs/Steam_Workshop_Description_1.1.2.md](Steam_Workshop_Description_1.1.2.md) (sections BBCode EN et FR).
   - **Ordre recommandé des 6 captures promotionnelles** (`Docs/promo_1.1.2/`) :
     1. `01_main_ui_discoveries.png` — Vue principale *Découverts* avec Polaroid et compteurs anti-spoiler.
     2. `02_polaroid_memory.png` — Visionneuse Polaroid 16:9 agrandie.
     3. `03_hidden_secret_and_hints.png` — Secret caché, Guide universel et confirmations anti-spoiler.
     4. `04_secret_options_unlock.png` — Options secrètes déblocables (DevMode OFF, aucune ligne debug).
     5. `05_settings_and_compat.png` — Paramètres de Spoil Check (fréquence des guides, tests automatisés, diagnostic de compatibilité).
     6. `06_spoiler_alert_dev.png` — Écran `SPOILER ALERT` pour développeurs et agents IA.
4. Passer la visibilité sur **Public** après vérification visuelle de la page Workshop.
