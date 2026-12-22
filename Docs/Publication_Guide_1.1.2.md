# Guide de publication — Spoil Check V1.1.2 (API v1.2)

Ce document décrit la procédure humaine complète pour publier la première version publique de **Spoil Check (`V1.1.2`)** sur Git / GitHub et sur le Steam Workshop. Aucune publication automatique ni aucun `git push` n'a été effectué par l'agent.

---

## 1. Pré-requis humain avant publication

1. **Renseigner l'URL publique vérifiée du miroir GitHub** :
   - Remplacer `https://github.com/<GITHUB_ACCOUNT>/SpoilCheck` dans [Docs/Steam_Workshop_Description_1.1.2.md](Steam_Workshop_Description_1.1.2.md).
   - (Optionnel mais recommandé) Ajouter `<url>https://github.com/<GITHUB_ACCOUNT>/SpoilCheck</url>` dans `About/About.xml` puis relancer l'étape 2 ci-dessous.
2. **Vérifier les captures promotionnelles** dans `Docs/promo_1.1.2/` :
   - `01_main_ui_discoveries.png` — Interface principale (filtre *Découverts* par défaut, découvertes fictives, Polaroid et compteurs non révélateurs).
   - `02_polaroid_memory.png` — Visionneuse Polaroid souvenir agrandie.
   - `03_hidden_secret_and_hints.png` — Secret encore caché avec bouton Guide universel et garde anti-spoiler.
   - `04_secret_options_unlock.png` — Options secrètes déblocables dans un mod compatible (option débloquée + ligne anonymisée verrouillée).
   - `05_settings_and_compat.png` — Paramètres de Spoil Check (fréquence des guides, tests automatisés, diagnostic de compatibilité).
   - `06_spoiler_alert_dev.png` — Écran `SPOILER ALERT` pour les développeurs et agents IA.
3. **Vérifier l'identité visuelle** :
   - `About/Preview.png` (`1024×576`, 923,8 Ko < 1 Mo, format 16:9 Steam Workshop).
   - `About/ModIcon.png` (`128×128` RGBA transparent, icône des paramètres et gestionnaire de mods).

---

## 2. Reconstruire et contrôler le paquet distribuable

Exécuter le script reproductible depuis la racine du dépôt :

```powershell
pwsh -NoProfile -ExecutionPolicy Bypass -File Tools/BuildReleasePackage.ps1 -RimWorldDir "C:\chemin\vers\RimWorld"
```

Vérifications automatiques effectuées par le script :
- Compilation `Release` propre de `SpoilCheck.dll` (**sans** `SPOILCHECK_QA`) et `SpoilCheck.BridgeTools.dll`.
- Exclusion stricte de `DemoMods/`, `Examples/`, `Tests/`, `Tools/`, `.testdata/`, `.git/`, `bin/`, `obj/`, `*.pdb`, `RimBridgeServer.Sdk.dll`, `SpoilCheckDebugTestRunner.cs` et `TEST_RESULTS.md`.
- Contrôle de l'absence de tout chemin local privé (`F:\`, `C:\Users\`, etc.).
- Contrôle de l'absence de symboles QA dans `1.7/Assemblies/SpoilCheck.dll`.
- Contrôle de l'absence de tout lien Markdown relatif cassé dans le paquet.
- Production de `dist/SpoilCheck/` (prêt pour installation manuelle ou upload Workshop) et `dist/SpoilCheck-1.1.2.zip`.

---

## 3. Publication Git / Forgejo / GitHub (action humaine)

1. Contrôler l'historique local :
   ```powershell
   git status
   git log --oneline -n 10
   ```
2. Créer le tag annoté et pousser vers le dépôt distant :
   ```powershell
   git tag -a v1.1.2 -m "Spoil Check V1.1.2 — First public release (API v1.2)"
   git push origin main --follow-tags
   ```
3. Vérifier la synchronisation du miroir public GitHub (notamment les liens relatifs du `README.md`, la licence MIT `LICENSE` et les dossiers `Docs/fr/`, `Docs/en/`, `PublicBridge/`, `Examples/`, `DemoMods/`, `Tools/`).
4. Créer une Release GitHub `v1.1.2` et y attacher `dist/SpoilCheck-1.1.2.zip` pour les installations manuelles hors Steam.

---

## 4. Publication sur le Steam Workshop (action humaine)

1. Copier le dossier propre **`dist/SpoilCheck/`** (et **non** le dépôt de développement complet !) dans votre dossier `Mods/SpoilCheck/` utilisé pour l'upload Steam Workshop.
2. Lancer RimWorld 1.7 avec le mode développeur activé uniquement pour l'écran d'upload :
   - Ouvrir **Mods** → sélectionner **Spoil Check** → cliquer **Upload to Steam Workshop**.
   - Vérifier que `About/Preview.png` s'affiche correctement (`< 1 Mo`).
3. Sur la page Steam Workshop créée :
   - **Visibilité initiale** : *Amis uniquement* ou *Caché* le temps de vérifier la mise en page.
   - **Objets requis (*Required Items*)** : ajouter uniquement **Harmony** (`2009463077`). Ne marquer aucun DLC ni RimBridgeServer comme requis.
   - **Catégories / Tags** : `1.7`, `Mod`, `Framework` / `Utility` / `UI`.
   - **Description** : coller la version anglaise (et la version française si souhaité) depuis [Docs/Steam_Workshop_Description_1.1.2.md](Steam_Workshop_Description_1.1.2.md) avec l'URL GitHub vérifiée.
   - **Captures d'écran** : téléverser dans l'ordre `01` à `06` depuis `Docs/promo_1.1.2/`.
4. S'abonner une fois en tant que testeur ou passer la visibilité en **Public**.
5. Ajouter le `publishedFileId` généré si vous conservez `About/PublishedFileId.txt` pour les mises à jour futures.
