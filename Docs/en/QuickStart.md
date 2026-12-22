# Quick Start Guide — Spoil Check (API v1.2)

Integrate **Spoil Check** into any RimWorld 1.7 mod in **5 minutes** with **zero compile-time reference to `SpoilCheck.dll`**. When a player does not install Spoil Check, your mod continues running identically, with zero errors and no secret notifications.

---

## 1. Prerequisites

- RimWorld **1.7** (`.NET 10.0` / Waylith)
- The standalone public bridge file [`PublicBridge/SpoilCheckBridge.cs`](../../PublicBridge/SpoilCheckBridge.cs) ([GitHub](https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/PublicBridge/SpoilCheckBridge.cs))
- (Recommended) The shared manifest generator [`Tools/SpoilCheckTextGen/`](https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Tools/SpoilCheckTextGen) to maintain a single source of truth for your `01 / 02 / 03` texts
- (Optional) Three fictional demo mods: see [Demo Mods & Source Code Access](DemoMods.md)

> **Player vs. Developer distribution:** `Source/`, `PublicBridge/`, and `Docs/` are **not** bundled inside the Steam Workshop player install or player archive. All developer resources are freely hosted on GitHub: https://github.com/pgailloud/Rimworld-SpoilCheck

---

## 2. Obtain & Version the Zero-Reference Bridge

Fetch `PublicBridge/SpoilCheckBridge.cs` from the public GitHub repository (direct file download or Git clone) and **commit a copy directly into your own mod repository** (e.g. `Source/MyMod/Integration/SpoilCheckBridge.cs`):

```xml
<ItemGroup>
  <Compile Include="Integration\SpoilCheckBridge.cs" />
</ItemGroup>
```

> **Important:**
> - Do **not** add a `<Reference>` to `SpoilCheck.dll`. The bridge automatically binds via reflection to the versioned primitive-only ABI (`SpoilCheckAbiV1`).
> - **Never** point your `.csproj` to files inside a Steam Workshop installation (`PublicBridge/` is not shipped there, and Workshop folders auto-update without notice).

### Recommended Bridge Versioning Workflow

| Source | Purpose & Stability | Recommendation |
|---|---|---|
| **`main` branch** | Latest repository state on GitHub (`PublicBridge/SpoilCheckBridge.cs`). | Use while no published version tag exists yet or when testing a recent update. |
| **Published version (Git tag / Release)** | Frozen snapshot matching a specific Spoil Check release (once published on GitHub). | **Preferred upstream source** whenever a tagged release is available. |
| **Embedded copy in your mod** | Committed inside your own compatible mod's Git repository. | **Strongly recommended**: guarantees reproducible builds and gives you full control over when you upgrade the bridge. |

---

## 3. Declare Spoil Check as an Optional Dependency (`About/About.xml`)

In your mod's `About/About.xml`, add `<li>Laurient.SpoilCheck</li>` inside `<loadAfter>`:

```xml
<loadAfter>
  <!-- Keep all of your existing loadAfter entries (e.g. Ludeon.RimWorld, brrainz.harmony, etc.) -->
  <li>Ludeon.RimWorld</li>
  <li>Laurient.SpoilCheck</li>
</loadAfter>
```

Important rules:
- **Preserve all existing `<loadAfter>` entries** in your mod.
- **Do not** declare `Laurient.SpoilCheck` in `<modDependencies>`.
- **Do not** mark Spoil Check as a required item on Steam Workshop.
- When both mods are enabled, **Spoil Check must load before your compatible mod** (RimWorld's auto-sort handles this automatically via `<loadAfter>`).
- When Spoil Check is not installed or disabled, RimWorld must show **no missing-dependency warning**.

---

## 4. Create Your Single Source-of-Truth Manifest (`Spoilers/spoilcheck_secrets.xml`)

Create `Spoilers/spoilcheck_secrets.xml` at your mod's root:

```xml
<?xml version="1.0" encoding="utf-8"?>
<SpoilCheckManifest schemaVersion="1">
  <ModPackageId>author.mymod</ModPackageId>
  <ModName>My Mod</ModName>
  <KeyPrefix>MyMod</KeyPrefix>
  <MarkdownLanguage>English</MarkdownLanguage>
  <Languages>
    <li>English</li>
    <li>French</li>
  </Languages>

  <Secrets>
    <Secret id="author.mymod.quiet_spark" category="Discovery">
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

Import the shared MSBuild target at the bottom of your `.csproj` (complete minimal RimWorld 1.7 / Waylith template):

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
  <!-- Conditional import enabling community builds without a local Spoil Check clone -->
  <Import Project="path\to\Tools\SpoilCheckTextGen\SpoilCheck.CodeGen.targets" Condition="Exists('path\to\Tools\SpoilCheckTextGen\SpoilCheck.CodeGen.targets')" />
</Project>
```

> **Generated namespace:** `SpoilCheckManifestGenerated` is generated inside `$(RootNamespace)` by default (overridable via `<SpoilCheckGeneratedNs>`).

Every `dotnet build` validates your manifest and automatically generates:
- `1.7/Languages/English/Keyed/MyMod_SpoilCheck_Generated.xml` and `French/...`
- `Spoilers/01-DECOUVERTE.md`, `02-INDICES.md`, `03-REVELATIONS.md` (for personal reference, excluded from Workshop releases)
- `Generated/SpoilCheckManifest.g.cs` (compiled into your DLL so the `Spoilers/` folder is **never** required at runtime).

---

## 5. Register & Trigger Secrets in C#

In your `Mod` constructor:

```csharp
using SpoilCheck.Bridge;
using Verse;

public sealed class MyMod : Mod
{
    public MyMod(ModContentPack content) : base(content)
    {
        SpoilCheckManifestGenerated.RegisterAll();
    }
}
```

For an instant event:

```csharp
SpoilCheckBridge.NotifyInstant("author.mymod.quiet_spark", new BridgeOpportunityContext
{
    Map = pawn.Map,
    FocusCell = pawn.Position,
    Subjects = new List<Thing> { pawn },
    FramingRadiusCells = 4.5f
});
```

For a sustained observable window (works even while paused):

```csharp
long handle = SpoilCheckBridge.OpenOpportunity("author.mymod.quiet_spark", ctx);
// ... while active:
SpoilCheckBridge.UpdateOpportunity(handle, ctx);
// ... normal end (evaluates missed-opportunity letter if not discovered):
SpoilCheckBridge.CloseOpportunity(handle);
// ... OR explicit cancellation (never sends a missed-opportunity letter):
SpoilCheckBridge.CancelOpportunity(handle);
```

---

## 6. Read & Render a Secret Mod Option

```csharp
// Simulation always uses modDefault (15f) while the secret is hidden in the active profile!
float potency = SpoilCheckBridge.GetEffectiveFloat(
    "author.mymod.spark_potency",
    modDefault: 15f,
    localFallbackValue: Settings.FallbackPotency);

// Inside DoSettingsWindowContents(Rect inRect) — v1.2 struct overload (step, localized formatting, standalone tooltip & voluntary import):
SpoilCheckBridge.DrawModSecretOptionsHeader(listing, "author.mymod");
SpoilCheckBridge.DrawFloatSecretOption(
    listing,
    "author.mymod.spark_potency",
    "Hidden Spark Potency",
    ref Settings.FallbackPotency,
    min: 5f,
    max: 100f,
    new BridgeFloatOptionFormat
    {
        Step = 5f,
        DisplayMode = BridgeFloatDisplayMode.PercentDirect,
        Format = "0",
        FallbackTooltip = "Adjusts hidden spark potency."
    });
```

See the complete standalone compilable project in [`Examples/MinimalIntegration/`](https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Examples/MinimalIntegration) and the three demo mods documented in [Demo Mods & Source Code Access](DemoMods.md).
