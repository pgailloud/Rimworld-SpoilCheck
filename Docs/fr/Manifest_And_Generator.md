# Manifeste XML, validations et générateur commun (`SpoilCheckTextGen` v1.1.0)

Pour garantir une **source de vérité unique** sans divergence entre vos notes personnelles (`01 / 02 / 03`) et les textes affichés en jeu, Spoil Check (`Laurient.SpoilCheck`) fournit un générateur commun versionné (`Tools/SpoilCheckTextGen/`, **v1.1.0**) et une cible MSBuild réutilisable (`SpoilCheck.CodeGen.targets`).

Tous les ajouts v1.1 sont **facultatifs et 100 % rétrocompatibles** avec `schemaVersion="1"`.

---

## 1. Structure du manifeste (`Spoilers/spoilcheck_secrets.xml`)

```xml
<?xml version="1.0" encoding="utf-8"?>
<SpoilCheckManifest schemaVersion="1">
  <ModPackageId>auteur.monmod</ModPackageId>
  <ModName>Nom affiché du mod</ModName>
  <KeyPrefix>MonMod</KeyPrefix>
  <MarkdownLanguage>French</MarkdownLanguage>
  <Languages>
    <li>English</li>
    <li>French</li>
  </Languages>

  <Secrets>
    <Secret id="auteur.monmod.mon_secret" category="Discovery">
      <!-- Métadonnées documentaires facultatives (EXCLUES des fichiers distribués en jeu) -->
      <Metadata>
        <Rarity>Rare</Rarity>
        <Dlc>Core</Dlc>
        <LegacyId>MonMod_AncienId</LegacyId>
        <IntroducedIn>1.2.0</IntroducedIn>
        <ValidationNotes>Procédure de validation QA interne (réservée au fichier 03).</ValidationNotes>
      </Metadata>
      <!-- Notes techniques réservées aux développeurs (UNIQUEMENT dans 03-REVELATIONS.md, jamais en jeu) -->
      <DevNotes>Déclenché dans CompMonPhenomene.CompTick() ; fenêtre fermée dans PostDestroy.</DevNotes>

      <!-- Optionnel : requis pour Interaction (>= 2 mods) -->
      <RelatedMods>
        <li>auteur.mod_a</li>
        <li>auteur.mod_b</li>
      </RelatedMods>
      <!-- Optionnel : TOUS ces mods doivent être actifs (ET) -->
      <RequiredMods>
        <li>auteur.mod_a</li>
      </RequiredMods>
      <!-- Optionnel (v1.1) : AU MOINS UN de ces mods doit être actif (OU) -->
      <AnyRequiredMods>
        <li>auteur.variante_1</li>
        <li>auteur.variante_2</li>
      </AnyRequiredMods>

      <!-- Optionnel (v1.1) : prérequis obligatoires en ET strict évalués avant ObservationFlags -->
      <PrerequisiteFlags>UnfoggedZone,CustomPredicate</PrerequisiteFlags>
      <ObservationFlags>ColonistInvolved,DirectObservation</ObservationFlags>
      <CombineMode>AnyOf</CombineMode>
      <ObservationLevel>Normal</ObservationLevel>
      <AttentiveDurationSeconds>1.5</AttentiveDurationSeconds>
      <!-- Optionnel (défaut : false = observation attentive continue ; true = cumulative) -->
      <AttentiveCumulative>false</AttentiveCumulative>
      <ObservableAfterAction>false</ObservableAfterAction>
      <AllowMissedOpportunityLetter>true</AllowMissedOpportunityLetter>
      <LinkedOptions>
        <li>auteur.monmod.mon_option</li>
      </LinkedOptions>
      <Texts>
        <English>
          <Title>Enigmatic title (always free)</Title>
          <Hint>Search guide (unlocked via Universal Guide or Spoiler)</Hint>
          <Reveal>Full explanation (unlocked on Discovery or Spoiler)</Reveal>
        </English>
        <French>
          <Title>Titre énigmatique (toujours gratuit)</Title>
          <Hint>Guide de recherche (débloqué via Guide universel ou Spoiler)</Hint>
          <Reveal>Explication complète (débloquée à la découverte ou en Spoiler)</Reveal>
        </French>
      </Texts>
    </Secret>
  </Secrets>

  <Options>
    <!-- Attributs facultatifs v1.1 : min, max, step, displayMode (Raw|PercentRatio|PercentDirect|Multiplier) -->
    <Option id="auteur.monmod.mon_option" type="float" default="0.15" min="0.05" max="1.0" step="0.05" displayMode="PercentRatio">
      <DevNotes>Stocké en ratio 0.05..1.0 ; affiché en pourcentage localisé.</DevNotes>
      <RequiredSecrets>
        <li>auteur.monmod.mon_secret</li>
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

## 2. Sorties générées, confidentialité à 3 niveaux et distribution

Lors de la compilation (`dotnet build`), `SpoilCheckTextGen` v1.1.0 produit :
1. **`1.7/Languages/<Lang>/Keyed/<KeyPrefix>_SpoilCheck_Generated.xml`** : uniquement pour les langues déclarées dans `<Languages>`. Contient strictement les textes jouables (`Title`, `Hint`, `Reveal`, `Label`, `Tooltip`) — **jamais** `<Metadata>` ni `<DevNotes>`.
2. **`Generated/SpoilCheckManifest.g.cs`** : classe statique `SpoilCheckManifestGenerated.RegisterAll()` compilée dans votre DLL — **jamais** `<Metadata>` ni `<DevNotes>`.
3. **Trois fichiers Markdown personnels dans `Spoilers/`** respectant strictement les trois niveaux de confidentialité :
   - **`01-DECOUVERTE.md`** : **cases à cocher `- [ ]` / `- [x]`** dont l'état coché est **préservé automatiquement par identifiant stable** lors de chaque régénération, **statistiques agrégées** (progression cochée, total, catégories, rareté, DLC, options liées) et badges **strictement non révélateurs** (`Category`, `Rarity`, `Dlc`, `IntroducedIn`). Aucun indice, aucune révélation, aucune note technique ni procédure de reproduction.
   - **`02-INDICES.md`** : sections **repliables `<details>`** contenant uniquement les titres énigmatiques et guides de recherche (`<Hint>`).
   - **`03-REVELATIONS.md`** : sections **repliables `<details>`** contenant les explications complètes (`<Reveal>`), les métadonnées complètes (dont `<LegacyId>` et `<ValidationNotes>`), les options liées et les blocs **`<DevNotes>` réservés aux développeurs**.

### Distribution Workshop sans `Spoilers/`
Ni `Spoilers/spoilcheck_secrets.xml` ni les trois Markdown `01/02/03` ne sont lus en jeu. Excluez intégralement `Spoilers/` de vos packages Workshop.

### Traductions tierces (sans écrasement)
Les traducteurs tiers peuvent ajouter n'importe quelle langue dans `Languages/<Lang>/Keyed/` via les clés standard :
- Secrets : `<KeyPrefix>_SC_<id_slug>_Title`, `<KeyPrefix>_SC_<id_slug>_Hint`, `<KeyPrefix>_SC_<id_slug>_Reveal`
- Options : `<KeyPrefix>_SCOpt_<option_id_slug>_Label`, `<KeyPrefix>_SCOpt_<option_id_slug>_Tip`

---

## 3. Règle `SCG003` et codes d'erreur de validation à la compilation

Toute erreur bloque MSBuild avec le fichier et la ligne exacts :

| Code | Condition vérifiée |
|---|---|
| `SCG000` | Fichier manifeste introuvable ou XML syntaxiquement invalide |
| `SCG001` | Élément racine incorrect ou `schemaVersion` absent / non supporté (attendu : `1`) |
| `SCG002` | `<ModPackageId>`, `<KeyPrefix>` invalide ou `<Languages>` vide |
| `SCG003` | **`id` de secret invalide ou dupliqué** : les identifiants doivent être **strictement en minuscules** et correspondre à `^[a-z0-9][a-z0-9._-]{1,127}$` (ex. `auteur.monmod.mon_secret`). Les majuscules sont volontairement rejetées pour garantir la stabilité cross-OS et profil ; utilisez `<Metadata><LegacyId>` pour documenter un ancien identifiant migré. |
| `SCG004` | Catégorie inconnue (`Discovery`, `Exploit`, `Interaction`) |
| `SCG005` | Bloc `<Texts><Lang>` manquant ou `<Title>` / `<Hint>` / `<Reveal>` / `<Label>` vide |
| `SCG006` | Secret `Interaction` déclarant moins de 2 `<RelatedMods>` |
| `SCG007` | Option secrète avec `id` invalide (même règle minuscules) ou dupliqué, `type` inconnu (`bool|int|float|string`), `min`/`max`/`step` non numérique, `displayMode` inconnu (`Raw|PercentRatio|PercentDirect|Multiplier`) ou `<RequiredSecrets>` vide |

---

## 4. Compilation communautaire sans clone local de Spoil Check (MSBuild)

Pour qu'un contributeur puisse compiler votre mod par simple `dotnet build` **sans cloner localement le dépôt `Laurient.SpoilCheck`** :
1. Versionnez dans le dépôt de votre mod :
   - Votre copie de `SpoilCheckBridge.cs`,
   - Les fichiers générés `Generated/SpoilCheckManifest.g.cs` et `1.7/Languages/*/Keyed/*_SpoilCheck_Generated.xml`.
2. Rendez l'import de `SpoilCheck.CodeGen.targets` **conditionnel** dans votre `.csproj` :

```xml
<PropertyGroup>
  <SpoilCheckTargetsPath Condition="'$(SpoilCheckTargetsPath)' == ''">..\..\..\SpoilCheck\Tools\SpoilCheckTextGen\SpoilCheck.CodeGen.targets</SpoilCheckTargetsPath>
</PropertyGroup>

<!-- Si le dépôt SpoilCheck local est présent : régénération automatique à chaque build -->
<Import Project="$(SpoilCheckTargetsPath)" Condition="Exists('$(SpoilCheckTargetsPath)')" />

<!-- Sinon (build communautaire / CI sans clone SpoilCheck) : compile directement le .g.cs versionné -->
<ItemGroup Condition="!Exists('$(SpoilCheckTargetsPath)')">
  <Compile Include="Generated\SpoilCheckManifest.g.cs" Condition="Exists('Generated\SpoilCheckManifest.g.cs') and !(@(Compile->AnyHaveMetadataValue('Identity', 'Generated\SpoilCheckManifest.g.cs')))" />
</ItemGroup>
```

> Vous pouvez également forcer l'ignorance du générateur localement avec `dotnet build -p:SpoilCheckSkipCodeGen=true`.
