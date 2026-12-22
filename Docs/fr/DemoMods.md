# Mods de démonstration & accès aux sources — Spoil Check

Les trois mods de démonstration de **Spoil Check** — ainsi que les ressources de développement (`Source/`, `PublicBridge/` et `Docs/`) — sont volontairement **exclus du paquet joueur distribué sur le Steam Workshop** afin de garder l'installation joueur légère et propre. Toutes ces ressources sont disponibles gratuitement sur le dépôt public GitHub (licence MIT), avec des DLL déjà compilées pour RimWorld 1.7 pour les trois démonstrations.

---

## 1. Ressources publiques sur GitHub

| Ressource | Adresse directe |
|---|---|
| **Dépôt principal** | https://github.com/pgailloud/Rimworld-SpoilCheck |
| **Téléchargement de la branche principale (`main.zip`)** | https://github.com/pgailloud/Rimworld-SpoilCheck/archive/refs/heads/main.zip |
| **Mods de démonstration (`DemoMods/`)** | https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/DemoMods |
| **Sources du framework (`Source/`)** | https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Source |
| **Bridge public (`PublicBridge/`)** | https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/PublicBridge |
| **Fichier bridge autonome (`SpoilCheckBridge.cs`)** | https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/PublicBridge/SpoilCheckBridge.cs |
| **Exemple minimal (`Examples/MinimalIntegration/`)** | https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Examples/MinimalIntegration |
| **Générateur de textes (`Tools/SpoilCheckTextGen/`)** | https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Tools/SpoilCheckTextGen |
| **Documentation française (`Docs/fr/`)** | https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Docs/fr |
| **Documentation anglaise (`Docs/en/`)** | https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Docs/en |
| **Licence MIT (`LICENSE`)** | https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/LICENSE |

> **Branche `main` vs archives de version publiée :**
> - Le lien `main.zip` ci-dessus contient toujours l'état courant de la branche principale du dépôt (sources complètes, documentation, outils et démonstrations).
> - Lorsque des archives de version publiée (GitHub Releases, par exemple une archive principale et une archive dédiée aux démonstrations) sont publiées sur la page des Releases du dépôt, elles fournissent un instantané figé et prêt à extraire correspondant à une version précise du mod. Tant qu'une Release n'est pas publiée ou si vous préférez récupérer directement le dépôt, utilisez `main.zip` selon la procédure ci-dessous.

---

## 2. Présentation des trois mods de démonstration

Les trois démonstrations utilisent **exclusivement des secrets fictifs** conçus pour illustrer les mécaniques de Spoil Check sans jamais dévoiler ni gâcher les surprises de véritables mods compatibles :

- **`SpoilCheckDemoAlpha` (Whispering Cap)** : illustre les découvertes observables (y compris en pause), les exploits, la capture photographique Polaroid avec effets visuels Waylith, ainsi que les options secrètes liées à un ou plusieurs secrets.
- **`SpoilCheckDemoBeta` (Rust Lantern)** : illustre un second mod autonome doté de ses propres secrets fictifs, d'une observation par inspection et d'une option secrète dédiée.
- **`SpoilCheckDemoSynergy` (Alpha + Beta Interaction)** : illustre le rôle d'un **mod tiers** déclarant une **interaction inter-mods** entre *Demo Alpha* et *Demo Beta* sans modifier aucun des deux mods (collection *Interactions* dédiée, fiche partagée, état et Polaroid uniques).

Les solutions des secrets fictifs ne sont volontairement pas dévoilées dans ce guide afin que vous puissiez tester librement l'interface, les Guides universels et le comportement anti-spoiler.

---

## 3. Installation pour les joueurs (aucune connaissance technique requise)

Les DLL des démonstrations sont **déjà compilées** pour RimWorld 1.7 : aucun compilateur ni outil de développement n'est nécessaire.

### Étapes pas à pas

1. **Télécharger l'archive** :
   - Depuis le dépôt GitHub : téléchargez [main.zip](https://github.com/pgailloud/Rimworld-SpoilCheck/archive/refs/heads/main.zip) (ou, lorsqu'elle est publiée dans les GitHub Releases, l'archive dédiée `SpoilCheck-DemoMods-<version>.zip`).
2. **Décompresser l'archive** dans un dossier temporaire sur votre ordinateur.
3. **Localiser les trois dossiers de démonstration** :
   - Depuis `main.zip`, ouvrez le sous-dossier `Rimworld-SpoilCheck-main/DemoMods/` : vous y trouverez `SpoilCheckDemoAlpha`, `SpoilCheckDemoBeta` et `SpoilCheckDemoSynergy`.
   - Depuis une archive dédiée `SpoilCheck-DemoMods-<version>.zip`, les trois dossiers se trouvent directement à la racine de l'archive.
4. **Copier uniquement ces trois dossiers** dans le dossier `Mods/` de votre installation RimWorld (ex. `.../RimWorld/Mods/`).
5. **Vérifier l'arborescence obtenue** :

```text
RimWorld/
└── Mods/
    ├── SpoilCheckDemoAlpha/
    │   ├── About/
    │   ├── LoadFolders.xml
    │   └── 1.7/
    ├── SpoilCheckDemoBeta/
    │   ├── About/
    │   ├── LoadFolders.xml
    │   └── 1.7/
    └── SpoilCheckDemoSynergy/
        ├── About/
        ├── LoadFolders.xml
        └── 1.7/
```

6. **Activer les mods dans RimWorld** : activez **Harmony**, **Core**, **Spoil Check** (depuis le Steam Workshop ou votre installation manuelle) ainsi que les démonstrations souhaitées.
7. **Cliquer sur le tri automatique (*Auto-sort*)** de RimWorld afin que `Spoil Check` se charge avant les démonstrations.
8. **Lancer de préférence une nouvelle partie de test** (sauvegarde dédiée).

### Points importants à retenir

- **Ne copiez pas tout le dépôt `Rimworld-SpoilCheck-main/` dans `Mods/`** si vous utilisez déjà Spoil Check via le Steam Workshop : cela créerait une deuxième copie en conflit du framework. Copiez **uniquement** les dossiers de `DemoMods/`.
- Les démonstrations sont **entièrement facultatives** et ne sont pas nécessaires pour utiliser Spoil Check avec de vrais mods compatibles.
- Utilisez de préférence une **sauvegarde dédiée** pour vos essais ; les démonstrations peuvent ensuite être désactivées librement (avec les précautions habituelles de RimWorld lors du retrait d'un mod d'une sauvegarde existante).

---

## 4. Accès aux sources et aux outils pour les moddeurs

### Récupérer le dépôt complet

- **Téléchargement direct** : https://github.com/pgailloud/Rimworld-SpoilCheck/archive/refs/heads/main.zip
- **Clonage Git** :
  ```bash
  git clone https://github.com/pgailloud/Rimworld-SpoilCheck.git
  ```

### Où trouver chaque ressource dans le dépôt

- **Code source du framework** : `Source/SpoilCheck/` (et compagnon GABS facultatif `Source/SpoilCheck.BridgeTools/`) — [voir sur GitHub](https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Source)
- **Pont public sans dépendance DLL** : `PublicBridge/SpoilCheckBridge.cs` — [voir sur GitHub](https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/PublicBridge/SpoilCheckBridge.cs)
- **Exemple minimal compilable** : `Examples/MinimalIntegration/` — [voir sur GitHub](https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Examples/MinimalIntegration)
- **Trois exemples complets (démos)** : `DemoMods/` — [voir sur GitHub](https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/DemoMods)
- **Générateur de manifestes et textes (MSBuild + CLI)** : `Tools/SpoilCheckTextGen/` — [voir sur GitHub](https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Tools/SpoilCheckTextGen)

### Compiler le projet (prérequis réels)

- **Prérequis** : SDK **.NET 10.0**, une installation locale de **RimWorld 1.7** (fournissant `Assembly-CSharp.dll`, `UnityStubs.dll` et `Waylith.dll`) et **Harmony** (`0Harmony.dll` pour la compilation du framework).
- Exemple de compilation en ligne de commande (aucun chemin personnel codé en dur) :
  ```powershell
  dotnet build Source/SpoilCheck/SpoilCheck.csproj -c Release -p:RimWorldDir="C:\chemin\vers\RimWorld"
  ```
- Pour compiler votre propre mod compatible, vous n'avez besoin **ni de `SpoilCheck.dll` ni du code source du framework** : récupérez `PublicBridge/SpoilCheckBridge.cs` depuis GitHub (en privilégiant une version identifiée par un tag Git dès qu'elle est publiée), intégrez-en une copie dans votre propre dépôt et ne référencez jamais un dossier Steam Workshop. Consultez le [Guide de démarrage rapide](QuickStart.md) et le guide [Manifeste XML et générateur commun](Manifest_And_Generator.md).

### Rappel : intégration strictement facultative

Dans le fichier `About/About.xml` d'un mod compatible, déclarez Spoil Check **uniquement** dans `<loadAfter>` :

```xml
<loadAfter>
  <!-- Conservez toutes vos entrées loadAfter existantes -->
  <li>Laurient.SpoilCheck</li>
</loadAfter>
```

- **Conservez** toutes vos entrées `<loadAfter>` existantes.
- **Ne déclarez jamais** `Laurient.SpoilCheck` dans `<modDependencies>`.
- **Ne déclarez jamais** Spoil Check comme objet requis (*Required Item*) sur le Steam Workshop pour un mod compatible.
