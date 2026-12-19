# Intégration avancée & migration d'un mod existant (01 / 02 / 03)

---

## 1. Déclarer une interaction intermods depuis un mod tiers

Un mod tiers (`mod_c`) peut déclarer une interaction impliquant `mod_a` et `mod_b` **sans modifier `mod_a` ni `mod_b`** :

```xml
<Secret id="auteur.mod_c.synergie_ab" category="Interaction">
  <RelatedMods>
    <li>auteur.mod_a</li>
    <li>auteur.mod_b</li>
  </RelatedMods>
  <RequiredMods>
    <li>auteur.mod_a</li>
    <li>auteur.mod_b</li>
  </RequiredMods>
  ...
</Secret>
```

- L'interaction apparaît dans la collection dédiée **Interactions** (progression indépendante) **et** en référence dans les vues de `mod_a` et `mod_b`.
- L'ajout de cette interaction ne réduit jamais le pourcentage de la collection principale de `mod_a` ou `mod_b`.
- Un seul état, une seule date, un seul guide et une seule photo sont stockés pour `auteur.mod_c.synergie_ab`.
- Si `mod_b` est désactivé, l'interaction est exclue de la progression mais son historique reste intact dans le profil si `mod_b` est réactivé ultérieurement.

---

## 2. Rétablir une occasion toujours valide après sauvegarde et rechargement

Les handles retournés par `OpenOpportunity` sont des identifiants mémoire de session (non sérialisés directement par Spoil Check afin d'éviter toute fausse lettre d'occasion manquée au chargement).

Si votre mécanique possède un état persistant (un `Hediff`, un `ThingComp`, un `MapComponent` ou un `Lord`) qui reste **toujours observable après rechargement**, suivez cette procédure :

1. **Sérialisez** votre propre état métier (ex. `ActiveSceneCell` ou `IsActive` dans `ExposeData()`).
2. **Ne sérialisez pas** le `long handle` Spoil Check (remettez-le à `0` au chargement).
3. Dans **`MapComponent.FinalizeInit()`**, **`GameComponent.LoadedGame()`** ou **`ThingComp.PostSpawnSetup(respawningAfterLoad: true)`**, rouvrez l'occasion si l'état métier est toujours actif :

```csharp
public override void FinalizeInit()
{
    base.FinalizeInit();
    if (IsPhenomenonStillActive && activeHandle == 0)
    {
        activeHandle = SpoilCheckBridge.OpenOpportunity("auteur.monmod.mon_secret", new BridgeOpportunityContext
        {
            Map = map,
            FocusCell = phenomenonCell,
            Subjects = currentSubjects,
            FramingRadiusCells = 4.5f
        });
    }
}
```

- Si le secret avait déjà été découvert avant la sauvegarde, `OpenOpportunity` ne redéclenchera ni notification ni nouvelle photo.
- Si l'événement est interrompu avant son terme (ex. cible détruite ou annulée), appelez `SpoilCheckBridge.CancelOpportunity(activeHandle)` plutôt que `CloseOpportunity` pour éviter une fausse lettre d'occasion manquée.

---

## 3. Occasions simultanées

Un même secret peut avoir plusieurs occasions ouvertes en parallèle (ex. deux créatures réalisant la même action à deux endroits de la carte) :
- Conservez un `handle` distinct par instance.
- Si l'instance 1 se ferme (`CloseOpportunity(h1)`) alors que l'instance 2 (`h2`) est encore ouverte, Spoil Check **n'envoie pas** prématurément de lettre d'occasion manquée.
- Si les deux instances sont validées dans la même frame, Spoil Check garantit strictement **une seule découverte, une seule notification, une seule photo et une seule animation Polaroid**.

---

## 4. Rendu d'effets visuels personnalisés dans les photos (sans effets de bord)

Par sécurité, Spoil Check **n'invoque jamais `MapComponentUpdate()`** lors d'une capture photographique (afin de ne jamais réexécuter de logique métier ni provoquer d'effets de bord en pause). Les `Thing`, `Fleck`, couches `MapDrawer`, météo et `GameCondition` sont automatiquement capturés.

Si votre mod dessine un effet visuel/shader personnalisé directement depuis un `MapComponent` (en dehors des `Thing` ou `Fleck`) et souhaite qu'il apparaisse sur les photos Polaroid, enregistrez un callback de rendu purement visuel (API v1.1) :

```csharp
SpoilCheckBridge.RegisterPhotoVisualDrawer("auteur.monmod", (map, viewRect) =>
{
    map.GetComponent<MapComponent_MonMod>()?.DrawPureVisuals(viewRect);
});
```

- Votre callback doit rester **strictement visuel** (`Graphics.DrawMesh` / `GenDraw` uniquement, aucune mutation d'état de jeu).
- Il est isolé par un `try/catch` dédié et automatiquement désactivé après 3 exceptions.

---

## 5. Procédure courte : migrer un GeMiniMod existant (fichiers 01 / 02 / 03)

Cette procédure s'applique à n'importe quel mod existant utilisant la convention `Spoilers/01-DECOUVERTE.md`, `02-INDICES.md`, `03-REVELATIONS.md` :

1. **Ajouter le pont** : lier `PublicBridge/SpoilCheckBridge.cs` dans le `.csproj` du mod (sans référencer `SpoilCheck.dll`).
2. **Déclarer l'ordre de chargement facultatif (`About/About.xml`)** : ajouter `<li>Laurient.SpoilCheck</li>` dans `<loadAfter>` tout en conservant les entrées `<loadAfter>` existantes. **Ne jamais** ajouter `Laurient.SpoilCheck` dans `<modDependencies>` ni comme élément obligatoire sur le Steam Workshop (ainsi, Spoil Check se charge avant votre mod quand les deux sont actifs, et son absence ne provoque aucun avertissement de dépendance manquante).
3. **Créer le manifeste unique** `Spoilers/spoilcheck_secrets.xml` en attribuant à chaque secret un ID stable (`packageid.slug_stable`), sa catégorie (`Discovery` / `Exploit` / `Interaction`), ses options liées éventuelles et ses textes EN/FR correspondant aux sections 01, 02 et 03.
4. **Importer les targets MSBuild** (`SpoilCheck.CodeGen.targets`) dans le `.csproj` et lancer `dotnet build` : les `Keyed` XML jouables, `SpoilCheckManifest.g.cs` et les Markdown `01/02/03` sont générés et validés automatiquement.
5. **Brancher l'enregistrement** : appeler `SpoilCheckManifestGenerated.RegisterAll();` dans le constructeur de votre `Mod`.
6. **Brancher les déclencheurs** : aux points de détection existants du mod, remplacer les éventuels logs/flags ad hoc par `NotifyInstant` ou le cycle `OpenOpportunity` / `UpdateOpportunity` / `CloseOpportunity` / `CancelOpportunity`.
7. **Brancher les options secrètes** : remplacer la lecture directe des champs de `ModSettings` secrets par `SpoilCheckBridge.GetEffective*(...)` et utiliser les helpers `DrawModSecretOptionsHeader` / `Draw*SecretOption` dans `DoSettingsWindowContents`.
8. **Procédure de validation avant publication** :
   - Vérifier le **tri automatique de RimWorld** (*Auto-sort*) avec les deux mods actifs : `Laurient.SpoilCheck` doit être placé **avant** votre mod sans avertissement.
   - Vérifier le **tri automatique et la configuration des mods** sans Spoil Check : **aucun avertissement de dépendance manquante**, chargement sans erreur et fonctionnement nominal.
   - Tester le mod avec Spoil Check après exclusion complète du dossier `Spoilers/`.
