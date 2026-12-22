# Spoil Check (v1.1.2 — RimWorld 1.7)

*English first — [Version française ci-dessous](#spoil-check-v112--rimworld-17-français).*

---

## English

**Spoil Check** (`v1.1.2`, API `v1.2`) is an optional cross-mod discovery framework for **RimWorld 1.7** (Core only — no DLC required). It allows compatible mods to make their hidden mechanics, rare exploits, and cross-mod interactions browsable in-game while preserving the joy of natural discovery.

> **Framework notice:** Spoil Check requires compatible mods in order to display discoveries. It does **not** automatically detect or create secrets for mods that do not integrate it. Compatible mods continue working normally when Spoil Check is not installed.

### Requirements & Installation

- **Required dependency:** **Harmony** (`brrainz.harmony`). No DLC, GABS, or RimBridgeServer is required to play.
- **Installation:** Subscribe on Steam Workshop, or extract the `SpoilCheck/` folder from `SpoilCheck-1.1.2.zip` into your RimWorld `Mods/` directory.
- **Recommended load order** (handled automatically by RimWorld's *Auto-sort*):
  1. `Harmony` (`brrainz.harmony`)
  2. `Core` (`Ludeon.RimWorld`)
  3. `Spoil Check` (`Laurient.SpoilCheck`)
  4. Any compatible mods

### How It Works & Anti-Spoiler Protection

- **Spoiler-free by default:** The Spoil Check tab opens on the **Discovered** filter and hides empty categories, hidden totals, and filters from other colonies or profiles until you explicitly choose to view other states. Reading a locked hint or full explanation before discovery always requires explicit confirmation.
- **Natural discoveries & Polaroids:** Witnessing a hidden mechanic in-game (even while paused) captures a 16:9 first-discovery photograph stored outside your save files, accompanied by a skippable Polaroid animation.
- **Universal Field Guides (loot-only):** Rare loot items found in Core loot tables (configurable 0%–500%, never crafted or sold) let you legitimately unlock the search hint for a specific secret while keeping your right to discover it naturally and earn its Polaroid.
- **Local & Global profiles:** Each colony has its own Local Profile alongside one shared Global Profile. Nothing syncs automatically — copy discoveries manually in either direction with a preview that preserves natural discoveries and photos.
- **Progressive secret mod options:** Hidden options linked to secrets stay at their mod default values during simulation until unlocked or explicitly revealed in the active profile.

### Fictional Demo Mods

Three optional demonstration mods (`SpoilCheckDemoAlpha`, `SpoilCheckDemoBeta`, `SpoilCheckDemoSynergy`) use strictly fictional secrets so you can try Spoil Check without spoiling real mods. They are excluded from this player package and freely available on GitHub with pre-compiled DLLs:

- **Demo Mods Installation Guide (EN):** https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/Docs/en/DemoMods.md
- **Demo Mods Folder:** https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/DemoMods

### Save & Uninstall Precautions

- **Mid-save installation:** Spoil Check cannot retroactively detect past one-time events that occurred before it was enabled.
- **Removing Spoil Check mid-save:** If you disable Spoil Check, load a colony, and re-save it, RimWorld drops Spoil Check's local colony data from that save. Your Global Profile and saved PNG photographs on disk remain untouched.
- **Trying demo mods:** Always test optional demo mods in a dedicated save file.

### Online Documentation & Developer Resources

The framework source code, zero-reference public bridge (`SpoilCheckBridge.cs`), full documentation, integration examples, and manifest generator are distributed separately from this player package and hosted freely on GitHub under the MIT License:

- **GitHub Repository:** https://github.com/pgailloud/Rimworld-SpoilCheck
- **English Documentation:** https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Docs/en
- **Quick Start (EN):** https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/Docs/en/QuickStart.md
- **API Reference (EN):** https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/Docs/en/API_Reference.md
- **Public Bridge (`SpoilCheckBridge.cs`):** https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/PublicBridge/SpoilCheckBridge.cs
- **Framework Source Code:** https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Source

### Development Transparency

Spoil Check is a human-designed and human-directed project developed with the assistance of AI tools. The original concept, features, design choices, and final decisions are by **Laurient**. AI tools were used for code implementation, documentation, testing, and technical reviews.

### Author & License

By **Laurient** — Released under the [MIT License](LICENSE) (`Copyright (c) 2026 Laurient`). Requires **Harmony** by Andreas Pardeike.

---

## Spoil Check (v1.1.2 — RimWorld 1.7) — Français

**Spoil Check** (`v1.1.2`, API `v1.2`) est un framework facultatif de découvertes inter-mods pour **RimWorld 1.7** (Core uniquement, aucun DLC requis). Il permet aux mods compatibles de rendre leurs mécaniques cachées, exploits rares et interactions inter-mods consultables en jeu tout en préservant le plaisir de la découverte naturelle.

> **À propos du framework :** Spoil Check nécessite des mods compatibles pour proposer des découvertes. Il ne crée et ne détecte **pas** automatiquement de secrets pour les mods qui ne l'intègrent pas. Les mods compatibles continuent de fonctionner normalement si Spoil Check n'est pas installé.

### Prérequis et installation

- **Dépendance requise :** **Harmony** (`brrainz.harmony`). Aucun DLC, GABS ni RimBridgeServer n'est nécessaire pour jouer.
- **Installation :** Abonnez-vous sur le Steam Workshop ou extrayez le dossier `SpoilCheck/` de l'archive `SpoilCheck-1.1.2.zip` dans le dossier `Mods/` de RimWorld.
- **Ordre de chargement recommandé** (géré automatiquement par le tri automatique de RimWorld) :
  1. `Harmony` (`brrainz.harmony`)
  2. `Core` (`Ludeon.RimWorld`)
  3. `Spoil Check` (`Laurient.SpoilCheck`)
  4. Vos mods compatibles

### Fonctionnement et protection anti-spoiler

- **Anti-spoiler par défaut :** L'onglet Spoil Check s'ouvre sur le filtre **Découvert** et masque les catégories vides, le total des secrets cachés ainsi que les filtres d'une autre colonie ou d'un autre profil tant que vous ne choisissez pas explicitement un autre filtre. Lire un indice ou une explication avant découverte exige toujours une confirmation explicite.
- **Découvertes naturelles et Polaroids :** Assister à une mécanique cachée (même en pause) capture automatiquement une photographie 16:9 enregistrée hors des sauvegardes, accompagnée d'une animation Polaroid désactivable.
- **Guides universels (butin uniquement) :** Trouvés uniquement en butin Core (fréquence réglable de 0 % à 500 %, ni fabrication ni achat), ils débloquent légitimement l'indice d'un secret précis tout en conservant le droit à la découverte naturelle et au Polaroid.
- **Profils local et global isolés :** Chaque colonie dispose de son profil local, indépendant d'un profil global unique. Aucune synchronisation automatique : vous copiez vos trouvailles manuellement dans les deux sens avec aperçu des conflits préservant vos découvertes naturelles et photos.
- **Options secrètes progressives :** Tant qu'une option liée à un secret reste verrouillée dans le profil actif, la simulation utilise toujours la valeur par défaut du mod.

### Mods de démonstration fictifs

Trois mods de démonstration facultatifs (`SpoilCheckDemoAlpha`, `SpoilCheckDemoBeta`, `SpoilCheckDemoSynergy`) utilisent exclusivement des secrets fictifs pour découvrir le framework sans gâcher les surprises des vrais mods compatibles. Ils sont exclus de ce paquet joueur et disponibles gratuitement sur GitHub avec leurs DLL précompilées :

- **Guide d'installation des démonstrations (FR) :** https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/Docs/fr/DemoMods.md
- **Dossier des démonstrations :** https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/DemoMods

### Précautions concernant les sauvegardes et la désinstallation

- **Installation en cours de partie :** Spoil Check ne peut pas détecter rétroactivement les événements ponctuels survenus avant son activation.
- **Désinstallation en cours de partie :** Si vous désactivez Spoil Check, chargez une partie et la réenregistrez, RimWorld supprime les données locales de Spoil Check de cette sauvegarde. Votre profil global et vos photographies PNG sur disque restent intacts.
- **Essai des démonstrations :** Utilisez de préférence une sauvegarde dédiée pour tester les mods de démonstration.

### Documentation en ligne et ressources développeurs

Les sources du framework, le bridge public autonome (`SpoilCheckBridge.cs`), la documentation complète, les exemples d'intégration et le générateur de textes sont distribués séparément de ce paquet joueur et hébergés gratuitement sur GitHub sous licence MIT :

- **Dépôt GitHub :** https://github.com/pgailloud/Rimworld-SpoilCheck
- **Documentation française :** https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Docs/fr
- **Guide de démarrage rapide (FR) :** https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/Docs/fr/QuickStart.md
- **Référence API (FR) :** https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/Docs/fr/API_Reference.md
- **Bridge public (`SpoilCheckBridge.cs`) :** https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/PublicBridge/SpoilCheckBridge.cs
- **Sources du framework :** https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Source

### Transparence sur le développement

Spoil Check est un projet conçu et dirigé par un humain, développé avec l'assistance d'outils d'intelligence artificielle. Le concept original, les fonctionnalités, les choix de conception et les décisions finales sont de **Laurient**. L'intelligence artificielle a été utilisée pour l'implémentation du code, la documentation, les tests et les revues techniques.

### Auteur et licence

Par **Laurient** — Distribué sous [Licence MIT](LICENSE) (`Copyright (c) 2026 Laurient`). Requiert **Harmony** par Andreas Pardeike.
