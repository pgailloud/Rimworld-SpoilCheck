# XML Manifest, Compile-Time Validation & Shared Generator (`SpoilCheckTextGen`)

To eliminate drift between personal `01 / 02 / 03` spoiler notes and playable in-game localized strings, Spoil Check ships a shared, versioned generator (`Tools/SpoilCheckTextGen/`, v1.0.0) and reusable MSBuild targets (`SpoilCheck.CodeGen.targets`).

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
      <RelatedMods>
        <li>author.mod_a</li>
        <li>author.mod_b</li>
      </RelatedMods>
      <RequiredMods>
        <li>author.mod_a</li>
      </RequiredMods>
      <ObservationFlags>UnfoggedZone,DirectObservation</ObservationFlags>
      <CombineMode>AllOf</CombineMode>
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
    <Option id="author.mymod.my_option" type="float" default="15">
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

## 2. Generated Outputs & Clean Distribution

On every `dotnet build`, `SpoilCheckTextGen` produces:
1. **`1.7/Languages/<Lang>/Keyed/<KeyPrefix>_SpoilCheck_Generated.xml`** — strictly for languages listed in `<Languages>`.
2. **`Spoilers/01-DECOUVERTE.md`**, **`02-INDICES.md`**, **`03-REVELATIONS.md`** — personal readable summaries.
3. **`Generated/SpoilCheckManifest.g.cs`** — `SpoilCheckManifestGenerated.RegisterAll()` compiled directly into your assembly.

### Shipping Without `Spoilers/`
Neither `Spoilers/spoilcheck_secrets.xml` nor the `01/02/03` Markdown files are ever needed at runtime. You can exclude `Spoilers/` completely from Workshop uploads.

### Third-Party Translations
Translators can add any additional language via standard RimWorld `Languages/<Lang>/Keyed/` files without modifying your manifest, using the generated key naming convention:
- Secrets: `<KeyPrefix>_SC_<id_slug>_Title`, `<KeyPrefix>_SC_<id_slug>_Hint`, `<KeyPrefix>_SC_<id_slug>_Reveal`
- Secret options: `<KeyPrefix>_SCOpt_<option_id_slug>_Label`, `<KeyPrefix>_SCOpt_<option_id_slug>_Tip`

*(where `<id_slug>` replaces any non-alphanumeric character with `_`)*. Re-running the generator never touches undeclared language folders or separate Keyed XML files.

---

## 3. Compile-Time Validation Error Codes

| Code | Meaning |
|---|---|
| `SCG000` | Manifest file not found or malformed XML |
| `SCG001` | Invalid root element or unsupported `schemaVersion` (expected `1`) |
| `SCG002` | Missing `<ModPackageId>`, invalid `<KeyPrefix>`, or empty `<Languages>` |
| `SCG003` | Invalid (`^[a-z0-9][a-z0-9._-]{1,127}$`) or duplicate secret `id` |
| `SCG004` | Unknown category (allowed: `Discovery`, `Exploit`, `Interaction`) |
| `SCG005` | Missing language block or empty `<Title>` / `<Hint>` / `<Reveal>` / `<Label>` |
| `SCG006` | `Interaction` secret declaring fewer than 2 `<RelatedMods>` |
| `SCG007` | Invalid/duplicate option `id`, unsupported `type` (`bool|int|float|string`), or empty `<RequiredSecrets>` |
