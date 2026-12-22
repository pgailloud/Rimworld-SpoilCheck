# Guide de publication — Spoil Check V1.1.2 (API v1.2)

Ce document décrit la procédure manuelle complète pour publier la première version publique de **Spoil Check (`V1.1.2`)** sur Git / Forgejo / GitHub, créer la **GitHub Release `v1.1.2`** et téléverser le mod sur le **Steam Workshop**.

Aucune publication externe, aucun `git push`, aucun tag et aucune Release n'ont été exécutés automatiquement.

---

## 1. Archives finales prêtes à publier

| Archive | Chemin exact | Taille | Empreinte SHA-256 |
|---|---|---|---|
| **Mod principal (joueurs + Steam Workshop)** | `F:\Jeux\rimMods\SpoilCheck\dist\SpoilCheck-1.1.2.zip` | `1 356 006` octets (`1 324,2 Ko`) | `C2764CD38DDA382B10036C8CD36CFC7BAF0045D45224B1719CD4F99BDDA2CDE8` |
| **Mods de démonstration (indépendant)** | `F:\Jeux\rimMods\SpoilCheck\dist\SpoilCheck-DemoMods-1.1.2.zip` | `71 524` octets (`69,8 Ko`) | `1ABA1F3B859371841F3ECDEE95CB5902CF154337BE34CF1A476FAEA72B3CA8C0` |

Pour régénérer les deux archives et ré-exécuter l'audit complet (binaires ASCII/UTF-16, XML, liens relatifs et `/tree/main/` vs `/blob/main/` GitHub) :

```powershell
pwsh -NoProfile -ExecutionPolicy Bypass -File Tools/BuildReleasePackage.ps1 -RimWorldDir "C:\chemin\vers\RimWorld"
```

---

## 2. Publication Git / Forgejo / miroir GitHub (action humaine)

1. Vérifier l'état local :
   ```powershell
   git status
   git log --oneline -n 10
   ```
2. Créer le tag annoté et pousser vers Forgejo (sans modifier la configuration du miroir) :
   ```powershell
   git tag -a v1.1.2 -m "Spoil Check V1.1.2 — First public release (API v1.2)"
   git push origin main --follow-tags
   ```
3. Attendre la synchronisation du miroir public GitHub :
   `https://github.com/pgailloud/Rimworld-SpoilCheck`
4. **Checklist manuelle post-synchronisation (Complément 3)** — vérifier dans un navigateur que les nouveaux fichiers/liens suivants répondent en HTTP `200` après synchronisation du miroir :
   - `https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/LICENSE`
   - `https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/README.md`
   - `https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/Docs/fr/DemoMods.md`
   - `https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/Docs/en/DemoMods.md`
   - `https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/DemoMods`
   - `https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Source`
   - `https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/PublicBridge`
   - `https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/PublicBridge/SpoilCheckBridge.cs`
   - `https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Examples/MinimalIntegration`
   - `https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Tools/SpoilCheckTextGen`
   - `https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Tests/PublicBridgeDocConformance`
   - `https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/TEST_RESULTS.md`

---

## 3. Création manuelle de la GitHub Release `v1.1.2`

1. Ouvrir `https://github.com/pgailloud/Rimworld-SpoilCheck/releases/new`.
2. Sélectionner le tag **`v1.1.2`** et saisir le titre : `Spoil Check v1.1.2 (RimWorld 1.7 / API v1.2)`.
3. Joindre les deux archives compilées et validées :
   - `dist/SpoilCheck-1.1.2.zip` (paquet joueur principal — extraire dans `RimWorld/Mods/`)
   - `dist/SpoilCheck-DemoMods-1.1.2.zip` (les 3 mods de démonstration fictifs précompilés — extraire dans `RimWorld/Mods/`)
   - *(GitHub génère automatiquement en complément les archives de sources `Source code (zip)` et `Source code (tar.gz)`.)*
4. Coller les notes de publication proposées ci-dessous (EN + FR) puis publier la Release.

### Proposition de notes de publication GitHub (English)

```markdown
## Spoil Check v1.1.2 — First Public Release (RimWorld 1.7 / API v1.2)

**Spoil Check** is an optional cross-mod discovery framework for **RimWorld 1.7** (Core + Harmony only, no DLC required). It lets compatible mods make their hidden surprises, rare exploits, and cross-mod interactions browsable in-game while preserving natural discovery and Polaroid first-discovery souvenirs.

> **Framework notice:** Spoil Check requires compatible mods to display discoveries. It does not automatically generate secrets for unrelated mods.

### Downloads
- **`SpoilCheck-1.1.2.zip`** — Main mod package (extract `SpoilCheck/` into `RimWorld/Mods/`).
- **`SpoilCheck-DemoMods-1.1.2.zip`** — Optional standalone archive containing the three pre-compiled fictional demo mods (`SpoilCheckDemoAlpha`, `SpoilCheckDemoBeta`, `SpoilCheckDemoSynergy`) to try the framework safely without spoiling real mods. Extract the three folders into `RimWorld/Mods/`.

### Highlights
- **Spoiler-free by default:** Opens on the **Discovered** filter, hides empty categories and hidden-secret totals, and resets view state cleanly on colony/profile/test context changes.
- **Natural discoveries & 16:9 Polaroid souvenirs:** Automatic shader-preserving first-discovery photography (including while paused) with a skippable Polaroid animation and external photo storage.
- **Universal Field Guides:** Core loot-only consumable item (spawn rate configurable 0%–500%) to unlock hints legitimately without losing your natural Polaroid.
- **Isolated Local & Global profiles + per-profile secret mod options:** Manual bidirectional copy with conflict preview; locked secret options stay at their mod defaults during simulation.
- **Zero-reference API v1.2 (backwards compatible with v1.0 / v1.1 bridges):** Drop-in `PublicBridge/SpoilCheckBridge.cs`, built-in Mod Compatibility diagnostics, shared manifest generator (`Tools/SpoilCheckTextGen`), bilingual docs (`Docs/en/`, `Docs/fr/`), and optional GABS/RimBridgeServer anti-spoiler testing companion (`1.7/BridgeTools/SpoilCheck.BridgeTools.dll`).

### Checksums (SHA-256)
- `SpoilCheck-1.1.2.zip`: `C2764CD38DDA382B10036C8CD36CFC7BAF0045D45224B1719CD4F99BDDA2CDE8`
- `SpoilCheck-DemoMods-1.1.2.zip`: `1ABA1F3B859371841F3ECDEE95CB5902CF154337BE34CF1A476FAEA72B3CA8C0`

### Development Transparency & License
Human-designed and human-directed by **Laurient**, developed with the assistance of AI tools for code implementation, documentation, testing, and technical reviews. Released under the **MIT License**.
```

### Proposition de notes de publication GitHub (Français)

```markdown
## Spoil Check v1.1.2 — Première publication publique (RimWorld 1.7 / API v1.2)

**Spoil Check** est un mod facultatif et un framework ouvert pour **RimWorld 1.7** (Core + Harmony uniquement, aucun DLC requis). Il permet aux mods compatibles de rendre leurs surprises cachées, exploits rares et interactions inter-mods consultables en jeu tout en préservant la découverte naturelle et les souvenirs Polaroid.

> **Remarque :** Spoil Check est un framework qui nécessite des mods compatibles pour proposer des découvertes. Il ne génère pas automatiquement de secrets pour les mods qui ne l'intègrent pas.

### Téléchargements
- **`SpoilCheck-1.1.2.zip`** — Paquet principal du mod (extraire `SpoilCheck/` dans `RimWorld/Mods/`).
- **`SpoilCheck-DemoMods-1.1.2.zip`** — Archive indépendante facultative contenant les trois mods de démonstration fictifs précompilés (`SpoilCheckDemoAlpha`, `SpoilCheckDemoBeta`, `SpoilCheckDemoSynergy`) pour essayer le framework sans gâcher les vrais mods. Extraire les trois dossiers dans `RimWorld/Mods/`.

### Points forts
- **Anti-spoiler par défaut :** s'ouvre sur le filtre **Découvert**, masque les catégories vides et les totaux cachés, et réinitialise proprement l'état de consultation lors de tout changement de colonie, de profil ou de session de test.
- **Découvertes naturelles et Polaroids 16:9 :** capture photographique automatique préservant les shaders Waylith (y compris en pause), animation Polaroid désactivable et stockage des photos hors des sauvegardes.
- **Guides universels :** objet consommable obtenu exclusivement en butin Core (fréquence réglable de 0 % à 500 %) pour débloquer légitimement un indice tout en gardant le droit au Polaroid.
- **Profils local et global isolés + options secrètes par profil :** copie bidirectionnelle manuelle avec aperçu ; les options verrouillées conservent strictement la valeur par défaut du mod en simulation.
- **API v1.2 sans référence DLL (rétrocompatible v1.0 / v1.1) :** pont autonome `PublicBridge/SpoilCheckBridge.cs`, diagnostic de compatibilité intégré, générateur de manifestes (`Tools/SpoilCheckTextGen`), documentation bilingue (`Docs/fr/`, `Docs/en/`) et compagnon facultatif GABS/RimBridgeServer (`1.7/BridgeTools/SpoilCheck.BridgeTools.dll`).

### Empreintes (SHA-256)
- `SpoilCheck-1.1.2.zip` : `C2764CD38DDA382B10036C8CD36CFC7BAF0045D45224B1719CD4F99BDDA2CDE8`
- `SpoilCheck-DemoMods-1.1.2.zip` : `1ABA1F3B859371841F3ECDEE95CB5902CF154337BE34CF1A476FAEA72B3CA8C0`

### Transparence & licence
Projet conçu et dirigé par **Laurient**, développé avec l'assistance d'outils d'intelligence artificielle pour l'implémentation du code, la documentation, les tests et les revues techniques. Publié sous **licence MIT**.
```

---

## 4. Publication manuelle sur le Steam Workshop

1. Copier le dossier propre **`dist/SpoilCheck/`** (extrait de `dist/SpoilCheck-1.1.2.zip` — **ne pas** uploader le dépôt de développement complet !) dans votre dossier `Mods/SpoilCheck/` dédié à l'upload Workshop.
2. Lancer RimWorld 1.7 (DevMode activé uniquement pour l'écran d'upload) :
   - Ouvrir **Mods** → sélectionner **Spoil Check** → cliquer **Upload to Steam Workshop**.
   - Vérifier l'affichage de `About/Preview.png` (`1024×576`, `923,8 Ko < 1 Mo`) et de `About/ModIcon.png` (`128×128`).
3. Configurer la page Steam Workshop :
   - **Objets requis (*Required Items*)** : ajouter uniquement **Harmony** (`2009463077`). Ne marquer aucun DLC ni RimBridgeServer comme requis.
   - **Tags / Catégories** : `1.7`, `Mod`, `Utility` / `UI` / `Framework`.
   - **Descriptions prêtes à copier** : [Docs/Steam_Workshop_Description_1.1.2.md](Steam_Workshop_Description_1.1.2.md) (sections BBCode EN et FR).
   - **Ordre recommandé des 6 captures promotionnelles** (dossier `Docs/promo_1.1.2/`) :
     1. `01_main_ui_discoveries.png` — Vue principale *Découverts* avec Polaroid et compteurs anti-spoiler.
     2. `02_polaroid_memory.png` — Visionneuse Polaroid 16:9 agrandie.
     3. `03_hidden_secret_and_hints.png` — Secret caché, Guide universel et confirmations anti-spoiler.
     4. `04_secret_options_unlock.png` — Options secrètes déblocables (option débloquée + ligne anonymisée verrouillée, sans message debug).
     5. `05_settings_and_compat.png` — Paramètres de Spoil Check (fréquence des guides, tests automatisés, diagnostic de compatibilité).
     6. `06_spoiler_alert_dev.png` — Écran `SPOILER ALERT` pour développeurs et agents IA.
4. Passer la visibilité sur **Public** après vérification visuelle de la page Workshop.
