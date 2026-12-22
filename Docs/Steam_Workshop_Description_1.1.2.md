# Spoil Check — Steam Workshop Descriptions (EN & FR) — V1.1.2

> **Publication note:** Before pasting to Steam Workshop, replace `https://github.com/<GITHUB_ACCOUNT>/SpoilCheck` with your verified public GitHub repository URL.

---

## English Version (Steam Workshop)

```bbcode
[h1]Spoil Check — Cross-Mod Discovery Framework (RimWorld 1.7)[/h1]

[b]Spoil Check[/b] is an optional discovery framework for [b]RimWorld 1.7[/b] (Core + Harmony only — no DLC required). It lets compatible mods make their hidden surprises, rare exploits, and cross-mod interactions browsable in-game while preserving the joy of natural discovery.

[quote][b]Important:[/b] Spoil Check is a [b]framework[/b] for compatible mods. It does [b]not[/b] automatically create or detect secrets for mods that do not integrate it. Likewise, compatible mods remain 100% playable without Spoil Check installed.[/quote]

[hr][/hr]

[h2]For Players[/h2]

[list]
[*][b]Natural discoveries & Polaroid souvenirs:[/b] Witness a hidden mechanic in-game (even while paused) to automatically capture a 16:9 first-discovery photograph of the exact moment, presented with a skippable Polaroid animation and stored outside your save files.
[*][b]Spoiler-free by default:[/b] The Spoil Check tab opens on your [b]Discovered[/b] collection and hides empty categories and hidden-secret totals until you explicitly choose to browse hints or other states. Reading locked hints or full explanations without discovering them always requires explicit spoiler confirmation.
[*][b]Universal Field Guides (loot-only):[/b] Find rare [b]Universal Field Guides[/b] in Core loot tables (never crafted or sold; spawn frequency configurable from 0% to 500%) to legitimately unlock the search hint for a specific secret while keeping your right to discover it naturally and earn its Polaroid.
[*][b]Isolated Local & Global profiles:[/b] Each colony has its own Local Profile, alongside one shared Global Profile. No automatic sync — copy discoveries manually in either direction with a full conflict preview that preserves existing natural discoveries and photos.
[*][b]Progressive secret mod options:[/b] Compatible mods can link secret settings to hidden mechanics. Locked options always stay at their mod default during simulation until you unlock or explicitly reveal them in that profile.
[*][b]Optional missed-opportunity letters:[/b] If an observable secret happens while you were looking elsewhere, receive an optional humorous (or sober) notification with four configurable hint levels — or turn it off completely.
[*][b]Optional & non-intrusive:[/b] Requires only Harmony (`brrainz.harmony`). Works out of the box with zero DLCs and zero third-party tools.
[/list]

[h3]Load Order[/h3]
[olist]
[*]Harmony
[*]Core
[*]Spoil Check
[*]Any compatible mods
[/olist]

[hr][/hr]

[h2]For Modders[/h2]

Integrate Spoil Check into your RimWorld 1.7 mod in minutes with [b]zero compile-time dependency on SpoilCheck.dll[/b]:

[list]
[*][b]Zero-reference optional integration:[/b] Drop [b]PublicBridge/SpoilCheckBridge.cs[/b] into your mod and add [code]<li>Laurient.SpoilCheck</li>[/code] to [code]<loadAfter>[/code] only (never to [code]<modDependencies>[/code] or Steam Required Items). When Spoil Check is absent, your mod runs identically with O(1) overhead and zero errors.
[*][b]Versioned API v1.2 (backwards compatible with v1.0 / v1.1 bridges):[/b] Register discoveries, exploits, cross-mod interactions, sustained pause-compatible observation windows, pure-visual photo drawers, and per-profile secret mod options with localized formatting, presets, and voluntary standalone migration.
[*][b]Built-in Mod Compatibility diagnostics:[/b] Players see a clear status per compatible mod in Spoil Check's settings and can copy a sanitized technical diagnostic (zero secret IDs or contents).
[*][b]Bilingual documentation & examples (EN / FR):[/b] Quick Start, full API Reference, XML Manifest & Generator guide, 01/02/03 migration guide, compilable minimal example, and three fictional demo mods.
[*][b]Single-source-of-truth text generator:[/b] Shared MSBuild/CLI tool ([b]SpoilCheckTextGen[/b]) generating localized RimWorld Keyed XML, compiled C# registration, and personal 01/02/03 Markdown sheets without ever shipping spoiler files to players.
[*][b]Anti-spoiler automated testing protocol (GABS / RimBridgeServer):[/b] Optional companion ([b]1.7/BridgeTools/SpoilCheck.BridgeTools.dll[/b]) providing [b]TechnicalTesting[/b] and isolated [b]SecretTesting[/b] modes with an in-game [b]SPOILER ALERT[/b] screen for AI-assisted QA.
[/list]

[b]Public GitHub Repository (source code, MIT license, documentation, examples & generator):[/b]
[url=https://github.com/<GITHUB_ACCOUNT>/SpoilCheck]https://github.com/<GITHUB_ACCOUNT>/SpoilCheck[/url]

[hr][/hr]

[h3]License & Credits[/h3]
MIT License — Copyright (c) 2026 Laurient.
Requires [b]Harmony[/b] by Andreas Pardeike.
```

---

## Version française (Steam Workshop)

```bbcode
[h1]Spoil Check — Framework de découvertes inter-mods (RimWorld 1.7)[/h1]

[b]Spoil Check[/b] est un mod facultatif et un framework ouvert pour [b]RimWorld 1.7[/b] (Core + Harmony uniquement, aucun DLC requis). Il permet aux mods compatibles de rendre leurs surprises cachées, exploits rares et interactions inter-mods consultables en jeu tout en préservant le plaisir de la découverte naturelle.

[quote][b]Important :[/b] Spoil Check est un [b]framework[/b] destiné aux mods compatibles. Il ne crée et ne détecte [b]pas[/b] automatiquement de secrets pour les mods qui ne l'intègrent pas. À l'inverse, les mods compatibles continuent de fonctionner tout à fait normalement sans Spoil Check.[/quote]

[hr][/hr]

[h2]Pour les joueurs[/h2]

[list]
[*][b]Découvertes naturelles et souvenirs Polaroid :[/b] Assistez à une mécanique cachée en jeu (même en pause) pour capturer automatiquement une photographie 16:9 de l'instant exact, présentée par une animation Polaroid désactivable et enregistrée hors de vos sauvegardes.
[*][b]Protection anti-spoiler par défaut :[/b] L'interface s'ouvre sur le filtre [b]Découvert[/b] et masque les catégories vides ainsi que le nombre total de secrets cachés tant que vous ne choisissez pas explicitement d'afficher les autres états. Consulter un indice ou une explication sans l'avoir découvert exige toujours une confirmation explicite.
[*][b]Guides universels (butin uniquement) :[/b] Trouvez des [b]Guides universels[/b] rares dans le butin Core (ni fabrication ni achat ; fréquence réglable de 0 % à 500 %) pour débloquer légitimement l'indice de recherche d'un secret précis tout en conservant le droit à sa découverte naturelle et à son Polaroid.
[*][b]Profils local et global isolés :[/b] Chaque colonie possède son propre profil local, indépendant d'un profil global unique. Aucune synchronisation automatique : vous pouvez copier vos trouvailles manuellement dans les deux sens avec un aperçu détaillé préservant vos découvertes naturelles et photos existantes.
[*][b]Options secrètes déblocables progressivement :[/b] Les mods compatibles peuvent lier des réglages cachés à leurs secrets. Tant qu'une option reste masquée dans le profil actif, la simulation utilise strictement sa valeur par défaut.
[*][b]Lettres d'occasions manquées facultatives :[/b] Si un événement observable se termine hors de votre regard, recevez une notification humoristique (ou sobre) selon quatre niveaux d'indice — ou désactivez-la entièrement.
[*][b]Facultatif et léger :[/b] Ne requiert que Harmony (`brrainz.harmony`). Fonctionne sans DLC ni outil externe.
[/list]

[h3]Ordre de chargement[/h3]
[olist]
[*]Harmony
[*]Core
[*]Spoil Check
[*]Vos mods compatibles
[/olist]

[hr][/hr]

[h2]Pour les moddeurs[/h2]

Intégrez Spoil Check dans votre mod RimWorld 1.7 en quelques minutes, [b]sans aucune référence obligatoire à SpoilCheck.dll[/b] :

[list]
[*][b]Intégration facultative sans dépendance forte :[/b] Ajoutez le fichier autonome [b]PublicBridge/SpoilCheckBridge.cs[/b] à votre mod et déclarez uniquement [code]<li>Laurient.SpoilCheck</li>[/code] dans [code]<loadAfter>[/code] (jamais dans [code]<modDependencies>[/code] ni comme objet requis sur le Workshop). En l'absence de Spoil Check, votre mod fonctionne sans erreur et avec un coût O(1).
[*][b]API versionnée v1.2 (rétrocompatible avec les ponts v1.0 / v1.1) :[/b] Enregistrement de découvertes, exploits et interactions inter-mods, fenêtres d'observation temps réel compatibles avec la pause, rendu visuel opt-in pour les photos, options secrètes par profil avec formatage localisé, préréglages et migration volontaire depuis le mode autonome.
[*][b]Diagnostic de compatibilité intégré :[/b] Les paramètres de Spoil Check affichent l'état de chaque intégration détectée avec un bouton de copie de diagnostic technique (garanti sans identifiant ni texte de secret).
[*][b]Documentation bilingue et exemples (FR / EN) :[/b] Guide de démarrage rapide, référence exhaustive de l'API, documentation du manifeste XML et du générateur, guide de migration 01/02/03, exemple minimal compilable et trois mods de démonstration fictifs.
[*][b]Générateur unique de textes :[/b] L'outil MSBuild/CLI [b]SpoilCheckTextGen[/b] génère automatiquement les clés XML localisées, l'enregistrement C# et les fiches Markdown 01/02/03 sans jamais embarquer le dossier Spoilers dans la version joueur.
[*][b]Protocole de tests anti-spoiler (GABS / RimBridgeServer) :[/b] Compagnon facultatif ([b]1.7/BridgeTools/SpoilCheck.BridgeTools.dll[/b]) offrant les modes [b]TechnicalTesting[/b] et [b]SecretTesting[/b] isolé avec écran [b]SPOILER ALERT[/b] in-game pour les tests automatisés par agents IA.
[/list]

[b]Dépôt public GitHub (sources, licence MIT, documentation, exemples et générateur) :[/b]
[url=https://github.com/<GITHUB_ACCOUNT>/SpoilCheck]https://github.com/<GITHUB_ACCOUNT>/SpoilCheck[/url]

[hr][/hr]

[h3]Licence et crédits[/h3]
Licence MIT — Copyright (c) 2026 Laurient.
Requiert [b]Harmony[/b] par Andreas Pardeike.
```
