# Manifeste XML, validations et générateur commun (`SpoilCheckTextGen`)

Pour garantir une **source de vérité unique** sans divergence entre vos notes personnelles (`01 / 02 / 03`) et les textes affichés en jeu, Spoil Check fournit un générateur commun versionné (`Tools/SpoilCheckTextGen/`, v1.0.0) et une cible MSBuild réutilisable (`SpoilCheck.CodeGen.targets`).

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
      <!-- Optionnel : requis pour Interaction (>= 2 mods) -->
      <RelatedMods>
        <li>auteur.mod_a</li>
        <li>auteur.mod_b</li>
      </RelatedMods>
      <!-- Optionnel : mods devant être actifs pour que le secret soit disponible -->
      <RequiredMods>
        <li>auteur.mod_a</li>
      </RequiredMods>
      <ObservationFlags>UnfoggedZone,DirectObservation</ObservationFlags>
      <CombineMode>AllOf</CombineMode>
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
    <Option id="auteur.monmod.mon_option" type="float" default="15">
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

## 2. Sorties générées et autonomie de distribution

Lors de la compilation (`dotnet build`), `SpoilCheckTextGen` produit :
1. **`1.7/Languages/<Lang>/Keyed/<KeyPrefix>_SpoilCheck_Generated.xml`** : uniquement pour les langues déclarées dans `<Languages>`.
2. **`Spoilers/01-DECOUVERTE.md`**, **`02-INDICES.md`**, **`03-REVELATIONS.md`** : fichiers personnels lisibles (dans la langue `<MarkdownLanguage>`).
3. **`Generated/SpoilCheckManifest.g.cs`** : classe statique `SpoilCheckManifestGenerated.RegisterAll()` compilée dans votre DLL.

### Distribution Workshop sans `Spoilers/`
Ni `Spoilers/spoilcheck_secrets.xml` ni les trois Markdown `01/02/03` ne sont lus en jeu. Vous pouvez exclure intégralement le dossier `Spoilers/` de votre package Workshop : le mod distribué embarque ses textes localisables dans `1.7/Languages/` et ses métadonnées déclaratives dans sa DLL.

### Traductions tierces (sans écrasement)
Les traducteurs tiers peuvent ajouter n'importe quelle nouvelle langue (ex. `1.7/Languages/German/Keyed/...` ou un mod de traduction séparé) en utilisant les clés générées standard :
- Secrets : `<KeyPrefix>_SC_<id_slug>_Title`, `<KeyPrefix>_SC_<id_slug>_Hint`, `<KeyPrefix>_SC_<id_slug>_Reveal`
- Options secrètes : `<KeyPrefix>_SCOpt_<option_id_slug>_Label`, `<KeyPrefix>_SCOpt_<option_id_slug>_Tip`

*(où `<id_slug>` remplace tout caractère non alphanumérique par `_`)*. Le générateur ne touche **jamais** aux dossiers de langues non listés dans `<Languages>` ni aux autres fichiers `Keyed`.

---

## 3. Codes d'erreur de validation à la compilation

Toute erreur bloque la compilation MSBuild avec le chemin du fichier et le numéro de ligne exact :

| Code | Condition vérifiée |
|---|---|
| `SCG000` | Fichier manifeste introuvable ou XML syntaxiquement invalide |
| `SCG001` | Élément racine incorrect ou `schemaVersion` absent / non supporté (attendu : `1`) |
| `SCG002` | `<ModPackageId>`, `<KeyPrefix>` invalide ou `<Languages>` vide |
| `SCG003` | `id` de secret invalide (doit correspondre à `^[a-z0-9][a-z0-9._-]{1,127}$`) ou dupliqué |
| `SCG004` | Catégorie inconnue (valeurs autorisées : `Discovery`, `Exploit`, `Interaction`) |
| `SCG005` | Bloc `<Texts><Lang>` manquant ou `<Title>` / `<Hint>` / `<Reveal>` / `<Label>` vide |
| `SCG006` | Secret `Interaction` déclarant moins de 2 `<RelatedMods>` |
| `SCG007` | Option secrète avec `id` invalide/dupliqué, `type` inconnu (`bool|int|float|string`) ou `<RequiredSecrets>` vide |

---

## 4. Invocation CLI manuelle

```powershell
dotnet Tools/SpoilCheckTextGen/bin/Release/net10.0/SpoilCheckTextGen.dll `
  --manifest Spoilers/spoilcheck_secrets.xml `
  --mod-root . `
  --version-dir 1.7 `
  --csharp-out Source/MonMod/Generated/SpoilCheckManifest.g.cs `
  --namespace MonMod
```
