# XML Manifest, Compile-Time Validation & Shared Generator (`SpoilCheckTextGen` v1.1.0)

To maintain a **single source of truth** without drift between personal `01 / 02 / 03` spoiler notes and playable in-game localized strings, Spoil Check (`Laurient.SpoilCheck`) ships a shared, versioned generator (`Tools/SpoilCheckTextGen/`, **v1.1.0**) and reusable MSBuild targets (`SpoilCheck.CodeGen.targets`).

All v1.1 additions are **optional and 100% backwards-compatible** with `schemaVersion="1"`.

---

## 1. Manifest Schema (`Spoilers/spoilcheck_secrets.xml`)

```xml
<?xml version="1.0" encoding="utf-8"?>
<SpoilCheckManifest schemaVersion="1">
  <ModPackageId>author.mymod</ModPackageId>
  <ModName>Display Name</ModName>
  <KeyPrefix>MyMod</KeyPrefix>
  <MarkdownLanguage>English</MarkdownLanguage>
  <Languages>
    <li>English</li>
    <li>French</li>
  </Languages>

  <Secrets>
    <Secret id="author.mymod.my_secret" category="Discovery">
      <!-- Optional documentary metadata (EXCLUDED from shipped in-game files) -->
      <Metadata>
        <Rarity>Rare</Rarity>
        <Dlc>Core</Dlc>
        <LegacyId>MyMod_OldId</LegacyId>
        <IntroducedIn>1.2.0</IntroducedIn>
        <ValidationNotes>Internal QA verification notes (reserved for file 03).</ValidationNotes>
      </Metadata>
      <!-- Developer-only technical notes (ONLY in 03-REVELATIONS.md, never shipped in-game) -->
      <DevNotes>Triggered in CompMyMechanic.CompTick(); handle closed in PostDestroy.</DevNotes>

      <RelatedMods>
        <li>author.mod_a</li>
        <li>author.mod_b</li>
      </RelatedMods>
      <!-- Optional: ALL listed mods must be active (AND) -->
      <RequiredMods>
        <li>author.mod_a</li>
      </RequiredMods>
      <!-- Optional (v1.1): AT LEAST ONE listed mod must be active (OR) -->
      <AnyRequiredMods>
        <li>author.variant_1</li>
        <li>author.variant_2</li>
      </AnyRequiredMods>

      <!-- Optional (v1.1): mandatory AND prerequisites evaluated prior to ObservationFlags -->
      <PrerequisiteFlags>UnfoggedZone,CustomPredicate</PrerequisiteFlags>
      <ObservationFlags>ColonistInvolved,DirectObservation</ObservationFlags>
      <CombineMode>AnyOf</CombineMode>
      <ObservationLevel>Normal</ObservationLevel>
      <AttentiveDurationSeconds>1.5</AttentiveDurationSeconds>
      <!-- Optional (default: false = continuous attentive observation; true = cumulative) -->
      <AttentiveCumulative>false</AttentiveCumulative>
      <ObservableAfterAction>false</ObservableAfterAction>
      <AllowMissedOpportunityLetter>true</AllowMissedOpportunityLetter>
      <LinkedOptions>
        <li>author.mymod.my_option</li>
      </LinkedOptions>
      <Texts>
        <English>
          <Title>Enigmatic title (always free)</Title>
          <Hint>Search guide (unlocked via Universal Guide or Spoiler)</Hint>
          <Reveal>Full explanation (unlocked on Discovery or Spoiler)</Reveal>
        </English>
        <French>
          <Title>Titre énigmatique</Title>
          <Hint>Guide de recherche</Hint>
          <Reveal>Explication complète</Reveal>
        </French>
      </Texts>
    </Secret>
  </Secrets>

  <Options>
    <!-- Optional v1.1 attributes: min, max, step, displayMode (Raw|PercentRatio|PercentDirect|Multiplier) -->
    <Option id="author.mymod.my_option" type="float" default="0.15" min="0.05" max="1.0" step="0.05" displayMode="PercentRatio">
      <DevNotes>Stored as 0.05..1.0 ratio; formatted as localized percentage.</DevNotes>
      <RequiredSecrets>
        <li>author.mymod.my_secret</li>
      </RequiredSecrets>
      <Texts>
        <English>
          <Label>Secret option label</Label>
          <Tooltip>Tooltip shown once unlocked.</Tooltip>
        </English>
        <French>
          <Label>Libellé de l'option secrète</Label>
          <Tooltip>Infobulle affichée une fois débloquée.</Tooltip>
        </French>
      </Texts>
    </Option>
  </Options>
</SpoilCheckManifest>
```

---

## 2. Generated Outputs, 3-Tier Confidentiality & Distribution

On every `dotnet build`, `SpoilCheckTextGen` v1.1.0 generates:
1. **`1.7/Languages/<Lang>/Keyed/<KeyPrefix>_SpoilCheck_Generated.xml`** — strictly for languages declared in `<Languages>`. Contains only playable texts (`Title`, `Hint`, `Reveal`, `Label`, `Tooltip`) — **never** `<Metadata>` or `<DevNotes>`.
2. **`Generated/SpoilCheckManifest.g.cs`** — `SpoilCheckManifestGenerated.RegisterAll()` compiled into your assembly — **never** `<Metadata>` or `<DevNotes>`.
3. **Three personal Markdown files in `Spoilers/`** enforcing strict 3-tier confidentiality:
   - **`01-DECOUVERTE.md`**: **checkboxes `- [ ]` / `- [x]`** whose checked state is **automatically preserved by stable ID** across regenerations, **aggregated statistics** (checked progress, total, categories, rarity, DLC, linked options), and **strictly non-revealing badges** (`Category`, `Rarity`, `Dlc`, `IntroducedIn`). Never includes hints, reveals, validation notes, dev notes, or legacy IDs.
   - **`02-INDICES.md`**: **collapsible `<details>`** blocks containing only enigmatic titles and search guides (`<Hint>`).
   - **`03-REVELATIONS.md`**: **collapsible `<details>`** blocks containing full reveals (`<Reveal>`), full metadata (including `<LegacyId>` and `<ValidationNotes>`), linked options, and **`<DevNotes>` developer-only technical notes**.

### Shipping Without `Spoilers/`
Neither `Spoilers/spoilcheck_secrets.xml` nor the `01/02/03` Markdown files are read at runtime. Exclude `Spoilers/` completely from Workshop uploads.

### Third-Party Translations
Translators can add any additional language via standard RimWorld `Languages/<Lang>/Keyed/` files using the generated key naming convention:
- Secrets: `<KeyPrefix>_SC_<id_slug>_Title`, `<KeyPrefix>_SC_<id_slug>_Hint`, `<KeyPrefix>_SC_<id_slug>_Reveal`
- Options: `<KeyPrefix>_SCOpt_<option_id_slug>_Label`, `<KeyPrefix>_SCOpt_<option_id_slug>_Tip`

---

## 3. Rule `SCG003` & Compile-Time Validation Error Codes

| Code | Meaning |
|---|---|
| `SCG000` | Manifest file not found or malformed XML |
| `SCG001` | Invalid root element or unsupported `schemaVersion` (expected `1`) |
| `SCG002` | Missing `<ModPackageId>`, invalid `<KeyPrefix>`, or empty `<Languages>` |
| `SCG003` | **Invalid or duplicate secret `id`**: IDs must be **strictly lowercase** matching `^[a-z0-9][a-z0-9._-]{1,127}$` (e.g., `author.mymod.my_secret`). Uppercase characters are intentionally rejected for cross-platform profile stability; use `<Metadata><LegacyId>` to record a migrated older identifier. |
| `SCG004` | Unknown category (`Discovery`, `Exploit`, `Interaction`) |
| `SCG005` | Missing language block or empty `<Title>` / `<Hint>` / `<Reveal>` / `<Label>` |
| `SCG006` | `Interaction` secret declaring fewer than 2 `<RelatedMods>` |
| `SCG007` | Invalid (same lowercase rule) or duplicate option `id`, unsupported `type` (`bool|int|float|string`), non-numeric `min`/`max`/`step`, invalid `displayMode` (`Raw|PercentRatio|PercentDirect|Multiplier`), or empty `<RequiredSecrets>` |

---

## 4. Community Builds Without a Local Spoil Check Clone (MSBuild)

To allow contributors to run `dotnet build` **without cloning the `Laurient.SpoilCheck` repository locally**:
1. Commit inside your mod repository:
   - Your copy of `SpoilCheckBridge.cs`,
   - Generated `Generated/SpoilCheckManifest.g.cs` and `1.7/Languages/*/Keyed/*_SpoilCheck_Generated.xml`.
2. Import `SpoilCheck.CodeGen.targets` **conditionally** in your `.csproj`:

```xml
<PropertyGroup>
  <SpoilCheckTargetsPath Condition="'$(SpoilCheckTargetsPath)' == ''">..\..\..\SpoilCheck\Tools\SpoilCheckTextGen\SpoilCheck.CodeGen.targets</SpoilCheckTargetsPath>
</PropertyGroup>

<!-- When local SpoilCheck repo is present: auto-validate & regenerate on every build -->
<Import Project="$(SpoilCheckTargetsPath)" Condition="Exists('$(SpoilCheckTargetsPath)')" />

<!-- Otherwise (community / CI build without SpoilCheck clone): compile committed .g.cs directly -->
<ItemGroup Condition="!Exists('$(SpoilCheckTargetsPath)')">
  <Compile Include="Generated\SpoilCheckManifest.g.cs" Condition="Exists('Generated\SpoilCheckManifest.g.cs') and !(@(Compile->AnyHaveMetadataValue('Identity', 'Generated\SpoilCheckManifest.g.cs')))" />
</ItemGroup>
```

> You can also skip regeneration locally at any time via `dotnet build -p:SpoilCheckSkipCodeGen=true`.
