# Advanced Integration, Best Practices & Migration Guide (API v1.2)

---

## 1. Third-Party Cross-Mod Interactions (Including `<AnyRequiredMods>`)

A third-party mod (`mod_c`) can declare an interaction between `mod_a` and `mod_b` without modifying either mod:

```xml
<Secret id="author.mod_c.synergy_ab" category="Interaction">
  <RelatedMods>
    <li>author.mod_a</li>
    <li>author.mod_b</li>
  </RelatedMods>
  <RequiredMods>
    <li>author.mod_a</li>
  </RequiredMods>
  <!-- Optional v1.2: when mod_b has multiple variants/forks (OR logic) -->
  <AnyRequiredMods>
    <li>author.mod_b</li>
    <li>author.mod_b_continued</li>
  </AnyRequiredMods>
  ...
</Secret>
```

- For `Interaction` secrets, all `<RelatedMods>` are required **except** those listed inside `<AnyRequiredMods>`, which are evaluated with **OR** logic among themselves (at least one active).
- Unavailable interactions are automatically excluded from progression while preserving all saved history if dependencies return later.

---

## 2. Reliable Post-Reload Opportunity Restoration

Opportunity handles returned by `OpenOpportunity` are in-memory session handles: when loading a save, `SpoilCheckGameComponent.LoadedGame()` cleanly resets active runtime handles to avoid leaks or false missed-opportunity letters.

To avoid load-order races between your `GameComponent` / `MapComponent` and `SpoilCheckGameComponent.LoadedGame()`, always follow this pattern:

1. Serialize your own domain state in `ExposeData()` (cell, active stage, subject).
2. **Never** serialize the `long handle` (leave it `0` on load).
3. In **`GameComponent.LoadedGame()`**, schedule restoration via **`LongEventHandler.ExecuteWhenFinished(...)`** (after all `LoadedGame()` hooks and deferred bridge binding finish):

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

- Open an opportunity **only when its content is genuinely observable** (do not pre-open windows long before visual phenomena start).
- If an event aborts or becomes invalid before expiring naturally, call `SpoilCheckBridge.CancelOpportunity(handle)` instead of `CloseOpportunity(handle)`.
- During QA, check `SpoilCheckBridge.GetActiveOpportunityCount("author.mymod")` and `GetActiveOpportunitySecretIds("author.mymod")` to catch any forgotten open windows immediately.

---

## 3. Multi-Map Captures & the `map` Parameter in `RegisterPhotoVisualDrawer`

Spoil Check **never invokes `MapComponentUpdate()`** during photography (zero simulation side effects). `Thing`s, `Fleck`s, `MapDrawer` layers, weather, and `GameCondition` visuals are captured automatically.

If your mod draws custom off-Thing shaders via `RegisterPhotoVisualDrawer(modPackageId, Action<Map, CellRect>)`:

```csharp
SpoilCheckBridge.RegisterPhotoVisualDrawer("author.mymod", (map, viewRect) =>
{
    // IMPORTANT: ALWAYS use the `map` parameter, NEVER `Find.CurrentMap`!
    // Offscreen captures can photograph a second active colony (Map_1)
    // while the player camera stays on Map_0.
    map?.GetComponent<MapComponent_MyMod>()?.DrawPureVisuals(viewRect);
});
```

- Never reference `Find.CurrentMap` inside the drawer callback — always render from the passed `map`.
- Keep the callback strictly visual (`Graphics.DrawMesh` / `GenDraw` only; zero state mutation).

---

## 4. Developer Presets & Dynamic `ModSettings` Window Sizing

### Implementing Presets Without Altering Locked Options
Use `SetUnlocked*` and `ResetUnlockedOptionsForMod` (API v1.2): every call validates the live active profile, unlocked state, declared type, and `[Min, Max]` / `Step` bounds, safely skipping any still-locked option:

```csharp
// Example "Hard" preset: only already-unlocked options are updated!
SpoilCheckBridge.SetUnlockedFloat("author.mymod.intensity", 0.75f);
SpoilCheckBridge.SetUnlockedBool("author.mymod.advanced_mode", true);

// "Reset unlocked secret options" button:
int resetCount = SpoilCheckBridge.ResetUnlockedOptionsForMod("author.mymod");
```

### Dynamic Sizing of `DoSettingsWindowContents`
The height of your settings panel changes dynamically as options unlock and as profile notices or voluntary import buttons appear. **Never hardcode a fixed `ScrollView` height** — track `listing.CurHeight` across frames:

```csharp
private float lastViewHeight = 500f;

public override void DoSettingsWindowContents(Rect inRect)
{
    float viewWidth = inRect.width - 18f;
    Rect viewRect = new Rect(0f, 0f, viewWidth, Mathf.Max(inRect.height, lastViewHeight));
    Widgets.BeginScrollView(inRect, ref scrollPos, viewRect);
    var listing = new Listing_Standard();
    // Important: pass an unconstrained height to Listing_Standard so it never wraps into a second off-screen
    // column before you measure listing.CurHeight!
    listing.Begin(new Rect(0f, 0f, viewWidth, 100000f));
    // ... your controls + DrawModSecretOptionsHeader + Draw*SecretOption ...
    lastViewHeight = listing.CurHeight + 24f;
    listing.End();
    Widgets.EndScrollView();
}
```

---

## 5. Uninstalling Spoil Check & Retroactive Discovery Limits

- **Re-saving a game after uninstalling Spoil Check**: if a player removes `Laurient.SpoilCheck`, loads a save, and **saves over it**, RimWorld drops the missing `SpoilCheckGameComponent` from that new save file. However, the **Global Profile** (`SpoilCheck_Global.xml`) and all **saved PNG photographs** on disk remain untouched; reinstalling Spoil Check later lets the player manually copy discoveries back from Global → Local.
- **Retroactive discovery limits in an existing save**: installing Spoil Check (or adding compatible secrets) mid-save cannot retroactively replay punctual past events that the source mod did not persist. For persistent still-observable states (structures, active hediffs, ongoing effects), re-opening the opportunity via `LoadedGame()` + `LongEventHandler.ExecuteWhenFinished(...)` allows natural discovery as soon as the player observes it.

---

## 6. Integrator Migration Guide: API v1.0 / v1.1 → v1.2

All existing v1.0 and v1.1 integrations continue working **with zero mandatory changes** on Spoil Check V1.1. To adopt v1.2 features in a compatible mod:

1. **Update your embedded copy of `SpoilCheckBridge.cs`** from GitHub ([`PublicBridge/SpoilCheckBridge.cs`](https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/PublicBridge/SpoilCheckBridge.cs), preferring a published Git tag when available — never reference a Steam Workshop install) and verify `About/About.xml` uses `<loadAfter><li>Laurient.SpoilCheck</li></loadAfter>`, never `<modDependencies>`.
2. **Adopt `<PrerequisiteFlags>` + `<ObservationFlags>`** whenever a secret needs mandatory AND prerequisites (`UnfoggedZone,CustomPredicate`) combined with alternative triggers (`ColonistInvolved,DirectObservation` with `AnyOf`). Note: secrets using `<AnyRequiredMods>` or `<PrerequisiteFlags>` safely degrade (skipped with warning) on older v1.0/v1.1 Spoil Check hosts.
3. **Declare option bounds & display modes** in `spoilcheck_secrets.xml` (`min`, `max`, `step`, `displayMode`) and switch to the unambiguous struct overloads `DrawFloatSecretOption(..., new BridgeFloatOptionFormat { ... })` / `DrawIntSecretOption(..., new BridgeIntOptionFormat { ... })`.
4. **Route presets / reset buttons** through `SetUnlocked*` and `ResetUnlockedOptionsForMod`.
5. **Enrich manifests** with `<Metadata>` and `<DevNotes>` (strictly excluded from shipped game files) and use conditional MSBuild imports for community builds without a local Spoil Check clone.

---

## 7. Pre-Release Validation Checklist

1. Run **RimWorld's Auto-sort** with `Laurient.SpoilCheck` active: verify `Laurient.SpoilCheck` sorts **before** your mod with zero warnings.
2. Run **RimWorld's Auto-sort and launch without Spoil Check**: zero missing-dependency warnings, zero errors, full standalone behavior.
3. Test with Spoil Check active after **excluding the `Spoilers/` folder completely**.
4. Verify in DevMode that `SpoilCheckBridge.GetActiveOpportunityCount("author.mymod")` returns to `0` once your scenes end or cancel.

---

## 8. Compilable Examples, Demo Mods & Sources

- **Demo Mods & Source Code Access**: [DemoMods.md](DemoMods.md) ([`DemoMods/` on GitHub](https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/DemoMods))
- **Minimal Compilable Example**: [`Examples/MinimalIntegration/` on GitHub](https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Examples/MinimalIntegration)
- **Public GitHub Repository**: https://github.com/pgailloud/Rimworld-SpoilCheck
