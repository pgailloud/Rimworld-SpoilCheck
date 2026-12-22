# Guide de démarrage rapide — Spoil Check (API v1.2)

Ce guide explique comment intégrer **Spoil Check** dans un mod RimWorld 1.7 en **5 minutes**, **sans aucune dépendance obligatoire à `SpoilCheck.dll`**. Si le joueur n'installe pas Spoil Check, votre mod continue de fonctionner exactement comme avant, sans erreur et sans notification de secret.

---

## 1. Prérequis

- RimWorld **1.7** (`.NET 10.0` / Waylith)
- Le fichier public autoportant [`PublicBridge/SpoilCheckBridge.cs`](../../PublicBridge/SpoilCheckBridge.cs) ([GitHub](https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/PublicBridge/SpoilCheckBridge.cs))
- (Recommandé) L'outil générateur commun [`Tools/SpoilCheckTextGen/`](https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Tools/SpoilCheckTextGen) pour gérer la source de vérité unique de vos textes `01 / 02 / 03`
- (Facultatif) Les trois mods de démonstration fictifs : voir [Mods de démonstration & accès aux sources](DemoMods.md)

> **Séparation joueur / développeur :** Les dossiers `Source/`, `PublicBridge/` et `Docs/` ne sont **pas** inclus dans l'installation joueur du Steam Workshop ni dans l'archive joueur. Toutes les ressources développeurs sont distribuées gratuitement sur GitHub : https://github.com/pgailloud/Rimworld-SpoilCheck

---

## 2. Récupérer et versionner le pont sans référence DLL

Récupérez `PublicBridge/SpoilCheckBridge.cs` depuis le dépôt public GitHub (téléchargement direct du fichier ou clonage du dépôt) et **copiez-le directement dans votre propre dépôt** (ex. `Source/MonMod/Integration/SpoilCheckBridge.cs`) :

```xml
<ItemGroup>
  <Compile Include="Integration\SpoilCheckBridge.cs" />
</ItemGroup>
```

> **Important :**
> - Ne référencez **pas** `SpoilCheck.dll` dans votre `.csproj`. Le pont détecte Spoil Check au démarrage par réflexion sur une ABI primitive versionnée (`SpoilCheckAbiV1`).
> - Ne pointez **jamais** votre `.csproj` vers un fichier situé dans une installation Steam Workshop (celle-ci ne contient pas `PublicBridge/` et peut être mise à jour automatiquement sans préavis).

### Gestion recommandée des versions du bridge

| Source | Rôle et stabilité | Recommandation |
|---|---|---|
| **Branche `main`** | Dernier état de développement sur GitHub (`PublicBridge/SpoilCheckBridge.cs`). | Utile tant qu'aucun tag de version n'est encore publié ou pour tester une évolution récente. |
| **Version publiée (tag Git / Release)** | Instantané figé correspondant à une version précise de Spoil Check (lorsqu'une version identifiée est publiée sur GitHub). | **Source privilégiée** pour la production dès qu'un tag de version est disponible. |
| **Copie intégrée dans votre mod** | Fichier versionné dans le dépôt Git de votre propre mod compatible. | **Obligatoire en pratique** : garantit des compilations reproductibles et vous laisse le contrôle total du moment où vous mettez à jour le bridge. |

---

## 3. Déclarer Spoil Check comme dépendance facultative (`About/About.xml`)

Dans le fichier `About/About.xml` de votre mod, ajoutez `<li>Laurient.SpoilCheck</li>` dans la section `<loadAfter>` :

```xml
<loadAfter>
  <!-- Conservez toutes vos entrées loadAfter existantes (ex. Ludeon.RimWorld, brrainz.harmony, etc.) -->
  <li>Ludeon.RimWorld</li>
  <li>Laurient.SpoilCheck</li>
</loadAfter>
```

Règles impératives :
- **Conservez les entrées `<loadAfter>` existantes** de votre mod.
- **Ne déclarez pas** `Laurient.SpoilCheck` dans `<modDependencies>`.
- **Ne déclarez pas** Spoil Check comme élément obligatoire (*Required Item*) sur le Steam Workshop.
- Lorsque les deux mods sont actifs, **Spoil Check doit être chargé avant votre mod** (le tri automatique de RimWorld s'en charge grâce à `<loadAfter>`).
- Lorsque Spoil Check est absent, RimWorld n'affiche **aucun avertissement de dépendance manquante**.

---

## 4. Créer le manifeste XML unique (`Spoilers/spoilcheck_secrets.xml`)

Créez `Spoilers/spoilcheck_secrets.xml` à la racine de votre mod :

```xml
<?xml version="1.0" encoding="utf-8"?>
<SpoilCheckManifest schemaVersion="1">
  <ModPackageId>auteur.monmod</ModPackageId>
  <ModName>Mon Mod</ModName>
  <KeyPrefix>MonMod</KeyPrefix>
  <MarkdownLanguage>French</MarkdownLanguage>
  <Languages>
    <li>English</li>
    <li>French</li>
  </Languages>

  <Secrets>
    <Secret id="auteur.monmod.phenomene_cache" category="Discovery">
      <ObservationFlags>UnfoggedZone,DirectObservation</ObservationFlags>
      <CombineMode>AllOf</CombineMode>
      <ObservationLevel>Normal</ObservationLevel>
      <Texts>
        <English>
          <Title>The Quiet Spark</Title>
          <Hint>Watch closely near damp rocks during a storm.</Hint>
          <Reveal>Standing near damp rocks during a storm triggers a hidden spark that recharges nearby batteries.</Reveal>
        </English>
        <French>
          <Title>L'Étincelle Silencieuse</Title>
          <Hint>Observez attentivement près des rochers humides par temps d'orage.</Hint>
          <Reveal>La proximité des rochers humides durant un orage déclenche une étincelle cachée qui recharge les batteries proches.</Reveal>
        </French>
      </Texts>
    </Secret>
  </Secrets>
</SpoilCheckManifest>
```

Ajoutez l'import MSBuild à la fin de votre `.csproj` (exemple minimal complet pour RimWorld 1.7 / Waylith) :

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>disable</Nullable>
    <AppendTargetFrameworkToOutputPath>false</AppendTargetFrameworkToOutputPath>
    <CopyLocalLockFileAssemblies>false</CopyLocalLockFileAssemblies>
    <OutputPath>..\..\1.7\Assemblies\</OutputPath>
    <RimWorldDir Condition="'$(RimWorldDir)' == ''">$(RIMWORLD_DIR)</RimWorldDir>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include="path\to\PublicBridge\SpoilCheckBridge.cs" Link="SpoilCheckBridge.cs" />
    <Reference Include="Assembly-CSharp"><HintPath>$(RimWorldDir)\Assembly-CSharp.dll</HintPath><Private>false</Private></Reference>
    <Reference Include="UnityStubs"><HintPath>$(RimWorldDir)\UnityStubs.dll</HintPath><Private>false</Private></Reference>
  </ItemGroup>
  <!-- Import conditionnel permettant la compilation communautaire sans clone local de Spoil Check -->
  <Import Project="path\to\Tools\SpoilCheckTextGen\SpoilCheck.CodeGen.targets" Condition="Exists('path\to\Tools\SpoilCheckTextGen\SpoilCheck.CodeGen.targets')" />
</Project>
```

> **Espace de noms généré :** `SpoilCheckManifestGenerated` est généré par défaut dans `$(RootNamespace)` (surchargeable via `<SpoilCheckGeneratedNs>`).

À chaque `dotnet build`, le générateur valide votre manifeste et génère automatiquement :
- `1.7/Languages/English/Keyed/MonMod_SpoilCheck_Generated.xml` et `French/...`
- `Spoilers/01-DECOUVERTE.md`, `02-INDICES.md`, `03-REVELATIONS.md` (pour votre usage personnel, à exclure du Workshop)
- `Generated/SpoilCheckManifest.g.cs` (compilé dans votre DLL : le dossier `Spoilers/` n'est **pas** nécessaire en jeu).

---

## 5. Enregistrer et signaler vos secrets en C#

Dans votre classe `Mod` :

```csharp
using SpoilCheck.Bridge;
using Verse;

public sealed class MonMod : Mod
{
    public MonMod(ModContentPack content) : base(content)
    {
        SpoilCheckManifestGenerated.RegisterAll();
    }
}
```

Lorsqu'un événement instantané survient :

```csharp
SpoilCheckBridge.NotifyInstant("auteur.monmod.phenomene_cache", new BridgeOpportunityContext
{
    Map = pawn.Map,
    FocusCell = pawn.Position,
    Subjects = new List<Thing> { pawn },
    FramingRadiusCells = 4.5f
});
```

Pour un événement qui dure dans le temps (fenêtre observable, même en pause) :

```csharp
long handle = SpoilCheckBridge.OpenOpportunity("auteur.monmod.phenomene_cache", ctx);
// ... pendant l'action :
SpoilCheckBridge.UpdateOpportunity(handle, ctx);
// ... à la fin normale (évalue une lettre d'occasion manquée si non découvert) :
SpoilCheckBridge.CloseOpportunity(handle);
// ... ou en cas d'annulation (jamais de lettre d'occasion manquée) :
SpoilCheckBridge.CancelOpportunity(handle);
```

---

## 6. Lire et afficher une option secrète

```csharp
// En simulation : renvoie toujours la valeur par défaut (15f) tant que le secret est caché dans le profil actif !
float potency = SpoilCheckBridge.GetEffectiveFloat(
    "auteur.monmod.option_puissance",
    modDefault: 15f,
    localFallbackValue: Settings.FallbackPotency);

// Dans DoSettingsWindowContents(Rect inRect) — surcharge v1.2 (pas, formatage localisé, infobulle autonome & import volontaire) :
SpoilCheckBridge.DrawModSecretOptionsHeader(listing, "auteur.monmod");
SpoilCheckBridge.DrawFloatSecretOption(
    listing,
    "auteur.monmod.option_puissance",
    "Puissance cachée",
    ref Settings.FallbackPotency,
    min: 5f,
    max: 100f,
    new BridgeFloatOptionFormat
    {
        Step = 5f,
        DisplayMode = BridgeFloatDisplayMode.PercentDirect,
        Format = "0",
        FallbackTooltip = "Ajuste la puissance cachée."
    });
```

Voir aussi l'exemple complet et compilable dans [`Examples/MinimalIntegration/`](https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Examples/MinimalIntegration) ainsi que les trois démonstrations documentées dans [Mods de démonstration & accès aux sources](DemoMods.md).
