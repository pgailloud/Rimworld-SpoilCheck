# Intégration avancée, bonnes pratiques & migration (API v1.2)

---

## 1. Déclarer une interaction intermods (y compris avec `<AnyRequiredMods>`)

Un mod tiers (`mod_c`) peut déclarer une interaction impliquant `mod_a` et `mod_b` **sans modifier `mod_a` ni `mod_b`** :

```xml
<Secret id="auteur.mod_c.synergie_ab" category="Interaction">
  <RelatedMods>
    <li>auteur.mod_a</li>
    <li>auteur.mod_b</li>
  </RelatedMods>
  <RequiredMods>
    <li>auteur.mod_a</li>
  </RequiredMods>
  <!-- Optionnel v1.2 : si mod_b existe en plusieurs variantes/forks (règle OU) -->
  <AnyRequiredMods>
    <li>auteur.mod_b</li>
    <li>auteur.mod_b_continued</li>
  </AnyRequiredMods>
  ...
</Secret>
```

- Pour `Interaction`, tous les `<RelatedMods>` sont exigés **sauf** ceux déclarés dans `<AnyRequiredMods>`, qui fonctionnent en **OU** entre eux (au moins un actif).
- Si un mod requis est désactivé, l'interaction est exclue de la progression mais son historique reste intact dans le profil si le mod revient ultérieurement.

---

## 2. Restauration fiable des fenêtres après sauvegarde et rechargement

Les handles retournés par `OpenOpportunity` sont des identifiants mémoire de session : lors du chargement d'une partie, `SpoilCheckGameComponent.LoadedGame()` réinitialise proprement les opportunités actives en mémoire afin d'éviter toute fuite ou fausse lettre d'occasion manquée.

Pour éviter toute course d'ordre d'exécution entre votre `GameComponent` / `MapComponent` et `SpoilCheckGameComponent.LoadedGame()`, suivez impérativement ce patron :

1. **Sérialisez** votre état métier dans `ExposeData()` (ex. cellule, phase active, sujet).
2. **Ne sérialisez jamais** le `long handle` Spoil Check (remettez-le à `0` au chargement).
3. Dans **`GameComponent.LoadedGame()`**, planifiez la réouverture via **`LongEventHandler.ExecuteWhenFinished(...)`** (après que tous les `LoadedGame()` et l'initialisation différée du pont ont terminé) :

```csharp
public override void LoadedGame()
{
    base.LoadedGame();
    LongEventHandler.ExecuteWhenFinished(() =>
    {
        SpoilCheckBridge.SubscribeBridgeReady(() =>
        {
            RestoreStillObservableOpportunities();
        });
    });
}
```

- Ouvrez une occasion **uniquement au moment où son contenu est réellement observable** (ne pré-ouvrez pas une fenêtre 10 minutes avant l'apparition visuelle du phénomène).
- Si un événement est interrompu ou devient invalide avant d'avoir été observable, appelez `SpoilCheckBridge.CancelOpportunity(handle)` plutôt que `CloseOpportunity(handle)`.
- En QA ou mode développeur, utilisez `SpoilCheckBridge.GetActiveOpportunityCount("auteur.monmod")` et `GetActiveOpportunitySecretIds("auteur.monmod")` pour détecter immédiatement toute fenêtre oubliée ouverte.

---

## 3. Captures multicartes et paramètre `map` dans `RegisterPhotoVisualDrawer`

Spoil Check **n'invoque jamais `MapComponentUpdate()`** lors d'une photo (zéro effet de bord). Les `Thing`, `Fleck`, couches `MapDrawer`, météo et `GameCondition` sont capturés automatiquement.

Si votre mod dessine un shader/mesh personnalisé hors `Thing`/`Fleck` via `RegisterPhotoVisualDrawer(modPackageId, Action<Map, CellRect>)` :

```csharp
SpoilCheckBridge.RegisterPhotoVisualDrawer("auteur.monmod", (map, viewRect) =>
{
    // IMPORTANT : utilisez TOUJOURS le paramètre `map`, JAMAIS `Find.CurrentMap` !
    // Une capture hors écran peut photographier une seconde colonie active (Map_1)
    // alors que la caméra du joueur se trouve sur Map_0.
    map?.GetComponent<MapComponent_MonMod>()?.DrawPureVisuals(viewRect);
});
```

- N'utilisez **jamais** `Find.CurrentMap` à l'intérieur du callback : utilisez strictement le paramètre `map` fourni.
- Gardez le callback strictement visuel (`Graphics.DrawMesh` / `GenDraw` uniquement, aucune mutation d'état).

---

## 4. Préréglages développeurs et dimensionnement dynamique des fenêtres d'options

### Implémenter un préréglage sans altérer les options verrouillées
Utilisez `SetUnlocked*` et `ResetUnlockedOptionsForMod` (API v1.2) : chaque appel vérifie le profil actif, l'état déverrouillé, le type déclaré et les bornes `[Min, Max]` / `Step` et ignore silencieusement toute option encore verrouillée :

```csharp
// Exemple de préréglage "Difficile" : seules les options déjà déverrouillées sont modifiées !
SpoilCheckBridge.SetUnlockedFloat("auteur.monmod.intensite", 0.75f);
SpoilCheckBridge.SetUnlockedBool("auteur.monmod.mode_avance", true);

// Bouton "Réinitialiser les options secrètes déverrouillées" :
int resetCount = SpoilCheckBridge.ResetUnlockedOptionsForMod("auteur.monmod");
```

### Dimensionnement dynamique de `DoSettingsWindowContents`
La hauteur réelle d'un écran de paramètres varie selon le nombre d'options verrouillées vs déverrouillées, la présence du bandeau d'avis sobre et des boutons d'import volontaire. **Ne codez jamais une hauteur fixe de `ScrollView`** : mémorisez `listing.CurHeight` d'une frame à l'autre :

```csharp
private float lastViewHeight = 500f;

public override void DoSettingsWindowContents(Rect inRect)
{
    float viewWidth = inRect.width - 18f;
    Rect viewRect = new Rect(0f, 0f, viewWidth, Mathf.Max(inRect.height, lastViewHeight));
    Widgets.BeginScrollView(inRect, ref scrollPos, viewRect);
    var listing = new Listing_Standard();
    // Important : passez une hauteur non contrainte à Listing_Standard pour éviter le passage automatique
    // en 2e colonne hors écran avant d'avoir mesuré listing.CurHeight !
    listing.Begin(new Rect(0f, 0f, viewWidth, 100000f));
    // ... vos contrôles + DrawModSecretOptionsHeader + Draw*SecretOption ...
    lastViewHeight = listing.CurHeight + 24f;
    listing.End();
    Widgets.EndScrollView();
}
```

---

## 5. Désinstallation de Spoil Check & limites des découvertes rétroactives

- **Sauvegarde réenregistrée après désinstallation de Spoil Check** : si un joueur retire `Laurient.SpoilCheck`, charge une sauvegarde et la **réenregistre**, RimWorld ignore le `SpoilCheckGameComponent` absent et ses données locales ne seront plus écrites dans cette nouvelle sauvegarde. En revanche, le **profil global** (`SpoilCheck_Global.xml`) et les **photographies PNG** sur disque restent totalement intacts ; une réinstallation ultérieure permet de recopier manuellement le profil global vers le profil local.
- **Limites des découvertes rétroactives dans une partie existante** : ajouter Spoil Check (ou un mod compatible) au milieu d'une colonie déjà avancée ne peut pas rejouer rétroactivement des événements ponctuels passés dont le mod source n'a pas conservé de trace. En revanche, pour une mécanique à état persistant toujours observable (structure, hediff, phénomène actif), rouvrir l'occasion via `LoadedGame()` + `LongEventHandler.ExecuteWhenFinished(...)` permet sa découverte naturelle dès observation.

---

## 6. Guide de migration pour intégrateurs : API v1.0 / v1.1 → v1.2

Toutes les intégrations v1.0 et v1.1 existantes continuent de fonctionner **sans aucune modification obligatoire** sur Spoil Check V1.1. Pour tirer parti des nouveautés v1.2 dans un mod compatible :

1. **Mettre à jour votre copie embarquée de `SpoilCheckBridge.cs`** en la récupérant depuis GitHub ([`PublicBridge/SpoilCheckBridge.cs`](https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/PublicBridge/SpoilCheckBridge.cs), en privilégiant un tag de version publiée lorsqu'il est disponible — ne référencez jamais une installation Steam Workshop) et vérifier `About/About.xml` (`<loadAfter><li>Laurient.SpoilCheck</li></loadAfter>`, sans `<modDependencies>`).
2. **Remplacer les combinaisons ambiguës** par `<PrerequisiteFlags>` + `<ObservationFlags>` si un secret exige à la fois des prérequis obligatoires (`UnfoggedZone,CustomPredicate`) et des déclencheurs alternatifs (`ColonistInvolved,DirectObservation` en `AnyOf`). Note : un secret utilisant `<AnyRequiredMods>` ou `<PrerequisiteFlags>` sera ignoré proprement avec avertissement sur un ancien hôte Spoil Check v1.0/v1.1.
3. **Déclarer les bornes et formats d'options** dans `spoilcheck_secrets.xml` (`min`, `max`, `step`, `displayMode`) et utiliser les surcharges sans ambiguïté `DrawFloatSecretOption(..., new BridgeFloatOptionFormat { ... })` / `DrawIntSecretOption(..., new BridgeIntOptionFormat { ... })`.
4. **Brancher vos préréglages / boutons de réinitialisation** sur `SetUnlocked*` et `ResetUnlockedOptionsForMod`.
5. **Enrichir vos manifestes** avec `<Metadata>` et `<DevNotes>` (strictement exclus du jeu) et adopter l'import MSBuild conditionnel pour permettre la compilation communautaire sans clone local de Spoil Check.

---

## 7. Procédure de validation avant publication d'un mod compatible

1. Vérifier le **tri automatique de RimWorld** (*Auto-sort*) avec `Laurient.SpoilCheck` actif : `Laurient.SpoilCheck` doit être placé **avant** votre mod sans avertissement.
2. Vérifier le **tri automatique et le lancement sans Spoil Check** : zéro avertissement de dépendance manquante, zéro erreur, fonctionnement autonome intégral.
3. Vérifier le fonctionnement avec Spoil Check après **exclusion complète du dossier `Spoilers/`**.
4. Vérifier en mode développeur que `SpoilCheckBridge.GetActiveOpportunityCount("auteur.monmod")` revient bien à `0` lorsque vos scènes se terminent ou s'annulent.

---

## 8. Exemples compilables, démonstrations et sources

- **Mods de démonstration & accès aux sources** : [DemoMods.md](DemoMods.md) ([`DemoMods/` sur GitHub](https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/DemoMods))
- **Exemple minimal compilable** : [`Examples/MinimalIntegration/` sur GitHub](https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Examples/MinimalIntegration)
- **Dépôt public GitHub** : https://github.com/pgailloud/Rimworld-SpoilCheck
