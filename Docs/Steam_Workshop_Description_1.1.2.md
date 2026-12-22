# Spoil Check — Steam Workshop Descriptions (EN & FR) — V1.1.2

Both BBCode descriptions below are final and ready to copy-paste directly into the Steam Workshop (zero placeholders, zero local paths, verified GitHub URL `https://github.com/pgailloud/Rimworld-SpoilCheck`).

---

## English Version (Steam Workshop)

```bbcode
[h1]Spoil Check — Cross-Mod Discovery Framework (RimWorld 1.7)[/h1]

[b]Spoil Check[/b] is an optional discovery framework for [b]RimWorld 1.7[/b] (Core + Harmony only — no DLC required). It allows compatible mods to make their hidden mechanics, rare exploits, and cross-mod interactions browsable in-game while preserving the joy of natural discovery.

[quote][b]Important:[/b] Spoil Check is a [b]framework[/b] that requires compatible mods in order to offer discoveries. It does [b]not[/b] automatically create or detect secrets for mods that do not integrate it. Compatible mods are designed to remain playable on their own when Spoil Check is not installed.[/quote]

[hr][/hr]

[h2]For Players[/h2]

[list]
[*][b]Natural discoveries & Polaroid souvenirs:[/b] Witness a hidden mechanic in-game (even while paused) to automatically capture a 16:9 first-discovery photograph of the moment, presented with a skippable Polaroid animation and stored outside your save files.
[*][b]Spoiler-free by default:[/b] The Spoil Check tab opens on your [b]Discovered[/b] collection and hides empty categories, hidden-secret totals, and filters from other colonies or profiles until you explicitly choose to browse hints or other states. Reading locked hints or full explanations before discovery always requires explicit confirmation.
[*][b]Universal Field Guides (loot-only):[/b] Find rare [b]Universal Field Guides[/b] in Core loot tables (never crafted or sold; spawn frequency configurable from 0% to 500%) to legitimately unlock the search hint for a specific secret while keeping your right to discover it naturally and earn its Polaroid.
[*][b]Isolated Local & Global profiles:[/b] Each colony has its own Local Profile alongside one shared Global Profile. No automatic sync — copy discoveries manually in either direction with a full conflict preview that preserves existing natural discoveries and photographs.
[*][b]Progressive secret mod options:[/b] Compatible mods can link hidden settings to their secrets. Locked options stay at their mod defaults during simulation until you discover or explicitly reveal them in that profile.
[*][b]Optional missed-opportunity letters:[/b] If an observable secret event ends while you were looking elsewhere, receive an optional humorous (or sober) notification with four configurable hint levels — or turn it off completely.
[*][b]Required dependency:[/b] Requires only [b]Harmony[/b] ([code]brrainz.harmony[/code]). No DLC and no external developer tools are required to play.
[/list]

[h3]Load Order[/h3]
[olist]
[*]Harmony
[*]Core
[*]Spoil Check
[*]Any compatible mods
[/olist]

[hr][/hr]

[h2]Try Spoil Check with Fictional Demo Mods[/h2]

Three standalone demonstration mods ([b]SpoilCheckDemoAlpha[/b], [b]SpoilCheckDemoBeta[/b], and [b]SpoilCheckDemoSynergy[/b]) are freely available on GitHub with pre-compiled DLLs. They are intentionally excluded from the Steam Workshop player installation so they never clutter normal colonies, and they use strictly fictional secrets so you can explore the framework without spoiling real compatible mods.

[list]
[*][b]Demo Mods Installation Guide (EN):[/b] [url=https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/Docs/en/DemoMods.md]Docs/en/DemoMods.md[/url] ([url=https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/Docs/fr/DemoMods.md]Version française[/url])
[*][b]Demo Mods Folder:[/b] [url=https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/DemoMods]DemoMods/[/url]
[/list]

[hr][/hr]

[h2]For Modders & Developer Resources[/h2]

All developer resources (framework source code, public bridge, documentation, examples, and text generator) are hosted publicly on [b]GitHub[/b], freely available under the [b]MIT License[/b], and distributed [b]separately[/b] from the Steam Workshop player installation. Integrate Spoil Check into your RimWorld 1.7 mod with [b]no compile-time reference to SpoilCheck.dll[/b]:

[list]
[*][b]Optional zero-reference bridge:[/b] Copy [url=https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/PublicBridge/SpoilCheckBridge.cs]PublicBridge/SpoilCheckBridge.cs[/url] into your own mod repository and add [code]<li>Laurient.SpoilCheck</li>[/code] to [code]<loadAfter>[/code] only (preserving existing entries; never add it to [code]<modDependencies>[/code] or Steam Required Items). The bridge stays lightweight and safely inactive when Spoil Check is not installed.
[*][b]Versioned API v1.2 (backwards compatible with v1.0 / v1.1 bridges):[/b] Register discoveries, exploits, cross-mod interactions, sustained pause-compatible observation windows, opt-in visual photo drawers, and per-profile secret mod options with localized formatting, presets, and voluntary standalone migration.
[*][b]Built-in Mod Compatibility diagnostics:[/b] Players see a clear status per compatible mod in Spoil Check's settings and can copy a sanitized technical diagnostic (containing no secret IDs or secret text).
[*][b]Optional automated testing companion (GABS / RimBridgeServer):[/b] Includes an optional [code]1.7/BridgeTools/SpoilCheck.BridgeTools.dll[/code] runtime companion providing [b]TechnicalTesting[/b] and isolated [b]SecretTesting[/b] modes with a configurable in-game [b]SPOILER ALERT[/b] screen for AI-assisted QA. Never required for players.
[/list]

[h3]Direct GitHub Links[/h3]
[list]
[*][b]Full Repository:[/b] [url=https://github.com/pgailloud/Rimworld-SpoilCheck]https://github.com/pgailloud/Rimworld-SpoilCheck[/url]
[*][b]Framework Source Code:[/b] [url=https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Source]Source/[/url]
[*][b]English Documentation:[/b] [url=https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Docs/en]Docs/en/[/url] ([url=https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/Docs/en/QuickStart.md]QuickStart[/url] | [url=https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/Docs/en/API_Reference.md]API Reference[/url])
[*][b]French Documentation:[/b] [url=https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Docs/fr]Docs/fr/[/url] ([url=https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/Docs/fr/QuickStart.md]QuickStart FR[/url] | [url=https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/Docs/fr/API_Reference.md]Référence API[/url])
[*][b]Public Bridge:[/b] [url=https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/PublicBridge/SpoilCheckBridge.cs]PublicBridge/SpoilCheckBridge.cs[/url]
[*][b]Minimal Compilable Example:[/b] [url=https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Examples/MinimalIntegration]Examples/MinimalIntegration/[/url]
[*][b]Demo Mods:[/b] [url=https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/DemoMods]DemoMods/[/url]
[*][b]Shared Text Generator:[/b] [url=https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Tools/SpoilCheckTextGen]Tools/SpoilCheckTextGen/[/url]
[/list]

[hr][/hr]

[h2]Development Transparency[/h2]

Spoil Check is a human-designed and human-directed project developed with the assistance of AI tools.

The original concept, features, design choices, and final decisions are by Laurient.

AI tools were used for code implementation, documentation, testing, and technical reviews.

[hr][/hr]

[h3]License & Credits[/h3]
[url=https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/LICENSE]MIT License[/url] — Copyright (c) 2026 Laurient.
Requires [b]Harmony[/b] by Andreas Pardeike.
```

---

## Version française (Steam Workshop)

```bbcode
[h1]Spoil Check — Framework de découvertes inter-mods (RimWorld 1.7)[/h1]

[b]Spoil Check[/b] est un mod facultatif et un framework ouvert pour [b]RimWorld 1.7[/b] (Core + Harmony uniquement, aucun DLC requis). Il permet aux mods compatibles de rendre leurs mécaniques cachées, exploits rares et interactions inter-mods consultables en jeu tout en préservant le plaisir de la découverte naturelle.

[quote][b]Important :[/b] Spoil Check est un [b]framework[/b] qui nécessite des mods compatibles pour proposer des découvertes. Il ne crée et ne détecte [b]pas[/b] automatiquement de secrets pour les mods qui ne l'intègrent pas. Les mods compatibles sont conçus pour rester utilisables par eux-mêmes lorsque Spoil Check n'est pas installé.[/quote]

[hr][/hr]

[h2]Pour les joueurs[/h2]

[list]
[*][b]Découvertes naturelles et souvenirs Polaroid :[/b] Assistez à une mécanique cachée en jeu (même en pause) pour capturer automatiquement une photographie 16:9 de l'instant, présentée par une animation Polaroid désactivable et enregistrée hors de vos sauvegardes.
[*][b]Protection anti-spoiler par défaut :[/b] L'interface s'ouvre sur le filtre [b]Découvert[/b] et masque les catégories vides, le nombre total de secrets cachés ainsi que les filtres d'une autre colonie ou d'un autre profil tant que vous ne choisissez pas explicitement d'afficher d'autres états. Consulter un indice ou une explication avant découverte exige toujours une confirmation explicite.
[*][b]Guides universels (butin uniquement) :[/b] Trouvez des [b]Guides universels[/b] rares dans le butin Core (ni fabrication ni achat ; fréquence réglable de 0 % à 500 %) pour débloquer légitimement l'indice de recherche d'un secret précis tout en conservant le droit à sa découverte naturelle et à son Polaroid.
[*][b]Profils local et global isolés :[/b] Chaque colonie possède son propre profil local, indépendant d'un profil global unique. Aucune synchronisation automatique : vous pouvez copier vos trouvailles manuellement dans les deux sens avec un aperçu détaillé préservant vos découvertes naturelles et photos existantes.
[*][b]Options secrètes déblocables progressivement :[/b] Les mods compatibles peuvent lier des réglages cachés à leurs secrets. Tant qu'une option reste verrouillée dans le profil actif, la simulation conserve sa valeur par défaut.
[*][b]Lettres d'occasions manquées facultatives :[/b] Si un événement observable s'achève hors de votre regard, recevez une notification humoristique (ou sobre) selon quatre niveaux d'indice — ou désactivez-la entièrement.
[*][b]Dépendance requise :[/b] Ne requiert que [b]Harmony[/b] ([code]brrainz.harmony[/code]). Aucun DLC et aucun outil de développement externe ne sont nécessaires pour jouer.
[/list]

[h3]Ordre de chargement[/h3]
[olist]
[*]Harmony
[*]Core
[*]Spoil Check
[*]Vos mods compatibles
[/olist]

[hr][/hr]

[h2]Essayer Spoil Check avec les mods de démonstration fictifs[/h2]

Trois mods de démonstration autonomes ([b]SpoilCheckDemoAlpha[/b], [b]SpoilCheckDemoBeta[/b] et [b]SpoilCheckDemoSynergy[/b]) sont disponibles gratuitement sur GitHub avec leurs DLL précompilées. Ils sont volontairement exclus de l'installation joueur du Steam Workshop afin de ne pas encombrer les parties normales, et utilisent exclusivement des secrets fictifs pour découvrir le framework sans gâcher les surprises des véritables mods compatibles.

[list]
[*][b]Guide d'installation des démonstrations (FR) :[/b] [url=https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/Docs/fr/DemoMods.md]Docs/fr/DemoMods.md[/url] ([url=https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/Docs/en/DemoMods.md]English version[/url])
[*][b]Dossier des démonstrations :[/b] [url=https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/DemoMods]DemoMods/[/url]
[/list]

[hr][/hr]

[h2]Pour les moddeurs et ressources développeurs[/h2]

Toutes les ressources de développement (sources du framework, bridge public, documentation, exemples et générateur de textes) sont hébergées sur [b]GitHub[/b], disponibles gratuitement sous [b]licence MIT[/b] et distribuées [b]séparément[/b] de l'installation joueur du Steam Workshop. Intégrez Spoil Check dans votre mod RimWorld 1.7 [b]sans référence obligatoire à SpoilCheck.dll[/b] :

[list]
[*][b]Bridge public facultatif sans dépendance forte :[/b] Copiez [url=https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/PublicBridge/SpoilCheckBridge.cs]PublicBridge/SpoilCheckBridge.cs[/url] dans le dépôt de votre mod et ajoutez uniquement [code]<li>Laurient.SpoilCheck</li>[/code] dans [code]<loadAfter>[/code] (en conservant vos entrées existantes ; ne l'ajoutez jamais dans [code]<modDependencies>[/code] ni comme objet requis sur le Workshop). Le bridge reste léger et proprement inactif lorsque Spoil Check n'est pas installé.
[*][b]API versionnée v1.2 (rétrocompatible avec les ponts v1.0 / v1.1) :[/b] Enregistrement de découvertes, exploits et interactions inter-mods, fenêtres d'observation temps réel compatibles avec la pause, rendu visuel opt-in pour les photos, options secrètes par profil avec formatage localisé, préréglages et migration volontaire depuis le mode autonome.
[*][b]Diagnostic de compatibilité intégré :[/b] Les paramètres de Spoil Check affichent l'état de chaque intégration détectée avec un bouton de copie de diagnostic technique (sans identifiant ni contenu de secret).
[*][b]Compagnon facultatif de tests automatisés (GABS / RimBridgeServer) :[/b] Inclut le compagnon d'exécution optionnel [code]1.7/BridgeTools/SpoilCheck.BridgeTools.dll[/code] offrant les modes [b]TechnicalTesting[/b] et [b]SecretTesting[/b] isolé avec écran [b]SPOILER ALERT[/b] configurable en jeu pour les tests assistés par IA. Jamais requis pour jouer.
[/list]

[h3]Liens directs GitHub[/h3]
[list]
[*][b]Dépôt complet :[/b] [url=https://github.com/pgailloud/Rimworld-SpoilCheck]https://github.com/pgailloud/Rimworld-SpoilCheck[/url]
[*][b]Sources du framework :[/b] [url=https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Source]Source/[/url]
[*][b]Documentation française :[/b] [url=https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Docs/fr]Docs/fr/[/url] ([url=https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/Docs/fr/QuickStart.md]QuickStart FR[/url] | [url=https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/Docs/fr/API_Reference.md]Référence API[/url])
[*][b]Documentation anglaise :[/b] [url=https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Docs/en]Docs/en/[/url] ([url=https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/Docs/en/QuickStart.md]QuickStart EN[/url] | [url=https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/Docs/en/API_Reference.md]API Reference[/url])
[*][b]Bridge public :[/b] [url=https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/PublicBridge/SpoilCheckBridge.cs]PublicBridge/SpoilCheckBridge.cs[/url]
[*][b]Exemple minimal :[/b] [url=https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Examples/MinimalIntegration]Examples/MinimalIntegration/[/url]
[*][b]Démonstrations :[/b] [url=https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/DemoMods]DemoMods/[/url]
[*][b]Générateur de textes :[/b] [url=https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Tools/SpoilCheckTextGen]Tools/SpoilCheckTextGen/[/url]
[/list]

[hr][/hr]

[h2]Transparence sur le développement[/h2]

Spoil Check est un projet conçu et dirigé par un humain, développé avec l'assistance d'outils d'intelligence artificielle.

Le concept original, les fonctionnalités, les choix de conception et les décisions finales sont de Laurient.

L'intelligence artificielle a été utilisée pour l'implémentation du code, la documentation, les tests et les revues techniques.

[hr][/hr]

[h3]Licence et crédits[/h3]
[url=https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/LICENSE]Licence MIT[/url] — Copyright (c) 2026 Laurient.
Requiert [b]Harmony[/b] par Andreas Pardeike.
```
