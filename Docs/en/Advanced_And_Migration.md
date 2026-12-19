# Advanced Integration & Migrating an Existing 01/02/03 Mod

---

## 1. Declaring Third-Party Cross-Mod Interactions

A third-party mod (`mod_c`) can declare an interaction between `mod_a` and `mod_b` without modifying either mod:

```xml
<Secret id="author.mod_c.synergy_ab" category="Interaction">
  <RelatedMods>
    <li>author.mod_a</li>
    <li>author.mod_b</li>
  </RelatedMods>
  <RequiredMods>
    <li>author.mod_a</li>
    <li>author.mod_b</li>
  </RequiredMods>
  ...
</Secret>
```

- Appears in the dedicated **Interactions** collection (independent progress counter) AND as a shared reference under both `mod_a` and `mod_b`.
- Never dilutes `mod_a`'s or `mod_b`'s main collection completion percentage.
- Shares a single state, date, Universal Guide unlock, notification, and Polaroid photo per profile.
- Automatically excluded from progression if a required mod is disabled, while preserving all saved history when that mod returns.

---

## 2. Restoring a Still-Valid Opportunity After Save & Reload

Opportunity handles returned by `OpenOpportunity` are in-memory session handles (intentionally not serialized by Spoil Check so saving/loading never fires false missed-opportunity letters).

If your mechanic has persistent state (`Hediff`, `ThingComp`, `MapComponent`, or `Lord`) that remains observable after reloading:

1. Serialize your own domain state in `ExposeData()`.
2. Do **not** serialize the `long handle` (leave it `0` on load).
3. In **`MapComponent.FinalizeInit()`**, **`GameComponent.LoadedGame()`**, or **`ThingComp.PostSpawnSetup(respawningAfterLoad: true)`**, re-open the opportunity if still active:

```csharp
public override void FinalizeInit()
{
    base.FinalizeInit();
    if (IsPhenomenonStillActive && activeHandle == 0)
    {
        activeHandle = SpoilCheckBridge.OpenOpportunity("author.mymod.my_secret", new BridgeOpportunityContext
        {
            Map = map,
            FocusCell = phenomenonCell,
            Subjects = currentSubjects,
            FramingRadiusCells = 4.5f
        });
    }
}
```

- Already-discovered secrets will never re-notify or overwrite their first-discovery photo.
- If the event is aborted rather than naturally expiring, call `SpoilCheckBridge.CancelOpportunity(activeHandle)` instead of `CloseOpportunity`.

---

## 3. Simultaneous Opportunities

- Multiple open handles for the same `secretId` may coexist freely.
- Closing handle 1 while handle 2 is still open never triggers a premature missed-opportunity letter.
- Simultaneous validation in the same frame guarantees strictly one discovery, one letter, one photo, and one Polaroid animation per `(profile, secretId)`.

---

## 4. Rendering Custom Off-Thing Visual Effects in Photos (Zero Side Effects)

For safety, Spoil Check **never invokes `MapComponentUpdate()`** during photo capture so third-party simulation logic can never re-run (including while paused). Vanilla and modded `Thing`s, `Fleck`s, `MapDrawer` layers, weather, and `GameCondition` visuals are captured automatically.

If your mod draws a custom shader/mesh directly inside a `MapComponent` (outside `Thing` or `Fleck`) and you want it visible in Polaroid photos, register a pure-visual callback (API v1.1):

```csharp
SpoilCheckBridge.RegisterPhotoVisualDrawer("author.mymod", (map, viewRect) =>
{
    map.GetComponent<MapComponent_MyMod>()?.DrawPureVisuals(viewRect);
});
```

- The callback must remain **strictly visual** (`Graphics.DrawMesh` / `GenDraw` only — no simulation state mutation).
- Faults are isolated per mod and auto-disabled after 3 exceptions.

---

## 5. Short Migration Checklist for an Existing 01/02/03 Mod

1. Link `PublicBridge/SpoilCheckBridge.cs` in your `.csproj` (no `SpoilCheck.dll` reference).
2. Declare optional load ordering in `About/About.xml`: add `<li>Laurient.SpoilCheck</li>` inside `<loadAfter>` while keeping all existing `<loadAfter>` entries. **Never** add `Laurient.SpoilCheck` to `<modDependencies>` or list it as a required item on Steam Workshop (this ensures Spoil Check loads before your mod when both are active, with zero missing-dependency warnings when Spoil Check is absent).
3. Create `Spoilers/spoilcheck_secrets.xml` with stable IDs (`packageid.stable_slug`), categories, linked options, and your 01/02/03 texts in English & French.
4. Import `Tools/SpoilCheckTextGen/SpoilCheck.CodeGen.targets` in your `.csproj` and run `dotnet build` to generate playable `Keyed` XMLs, `SpoilCheckManifest.g.cs`, and personal `01/02/03` Markdowns.
5. Call `SpoilCheckManifestGenerated.RegisterAll();` in your `Mod` constructor.
6. Hook your existing gameplay detection sites to `NotifyInstant` or `OpenOpportunity` / `UpdateOpportunity` / `CloseOpportunity` / `CancelOpportunity`.
7. Route secret settings through `SpoilCheckBridge.GetEffective*(...)` and render them with `DrawModSecretOptionsHeader` / `Draw*SecretOption`.
8. **Pre-release validation checklist**:
   - Run **RimWorld's Auto-sort** with both mods enabled: verify `Laurient.SpoilCheck` is sorted **before** your mod with zero warnings.
   - Run **RimWorld's Auto-sort and mod config check** without Spoil Check: verify **zero missing-dependency warnings**, zero errors, and full standalone behavior.
   - Test with Spoil Check active after excluding the `Spoilers/` folder completely.
