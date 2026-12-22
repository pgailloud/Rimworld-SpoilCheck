# Demo Mods & Source Code Access — Spoil Check

The three **Spoil Check** demonstration mods — as well as developer resources (`Source/`, `PublicBridge/`, and `Docs/`) — are intentionally **excluded from the Steam Workshop player package** to keep player installs clean and lightweight. All of these resources are freely available on the public GitHub repository under the MIT License, with pre-compiled RimWorld 1.7 DLLs for the three demo mods.

---

## 1. Public GitHub Resources

| Resource | Direct URL |
|---|---|
| **Main Repository** | https://github.com/pgailloud/Rimworld-SpoilCheck |
| **Download Main Branch (`main.zip`)** | https://github.com/pgailloud/Rimworld-SpoilCheck/archive/refs/heads/main.zip |
| **Demo Mods (`DemoMods/`)** | https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/DemoMods |
| **Framework Source Code (`Source/`)** | https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Source |
| **Public Bridge Folder (`PublicBridge/`)** | https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/PublicBridge |
| **Standalone Public Bridge (`SpoilCheckBridge.cs`)** | https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/PublicBridge/SpoilCheckBridge.cs |
| **Minimal Compilable Example (`Examples/MinimalIntegration/`)** | https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Examples/MinimalIntegration |
| **Shared Text Generator (`Tools/SpoilCheckTextGen/`)** | https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Tools/SpoilCheckTextGen |
| **English Documentation (`Docs/en/`)** | https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Docs/en |
| **French Documentation (`Docs/fr/`)** | https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Docs/fr |
| **MIT License (`LICENSE`)** | https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/LICENSE |

> **`main` branch vs. published release archives:**
> - The `main.zip` link above always provides the latest state of the repository's `main` branch (full source code, documentation, developer tools, and demo mods).
> - When published release archives (GitHub Releases — such as a main framework archive and a standalone demo mods archive) are posted on the repository's Releases page, they provide frozen, extract-and-play snapshots matching a specific version. Until a Release is published — or if you want the full repository directly — use `main.zip` as described below.

---

## 2. Overview of the Three Demo Mods

All three demo mods use **strictly fictional secrets** designed to showcase how Spoil Check works without ever spoiling real compatible mods:

- **`SpoilCheckDemoAlpha` (Whispering Cap)**: demonstrates observable discoveries (including while paused), exploits, Waylith shader-preserving Polaroid photography, and single-secret as well as multi-secret mod options.
- **`SpoilCheckDemoBeta` (Rust Lantern)**: demonstrates a second standalone mod with its own fictional secrets, inspection-based observation, and a dedicated secret option.
- **`SpoilCheckDemoSynergy` (Alpha + Beta Interaction)**: demonstrates how a **third-party mod** can declare a **cross-mod interaction** between *Demo Alpha* and *Demo Beta* without modifying either mod (dedicated *Interactions* collection, shared card, single state, and single Polaroid).

Solutions to the fictional demo secrets are intentionally omitted here so you can freely explore the UI, Universal Field Guides, and anti-spoiler protections.

---

## 3. Installation for Players (No Programming Required)

All three demo mods already include **pre-compiled RimWorld 1.7 DLLs** — no compiler or development tools are required.

### Step-by-Step Instructions

1. **Download the archive**:
   - From GitHub: download [main.zip](https://github.com/pgailloud/Rimworld-SpoilCheck/archive/refs/heads/main.zip) (or, once published on GitHub Releases, the standalone `SpoilCheck-DemoMods-<version>.zip` archive).
2. **Extract the archive** to a temporary folder on your computer.
3. **Locate the three demo mod folders**:
   - Inside `main.zip`, open `Rimworld-SpoilCheck-main/DemoMods/` to find `SpoilCheckDemoAlpha`, `SpoilCheckDemoBeta`, and `SpoilCheckDemoSynergy`.
   - Inside a standalone `SpoilCheck-DemoMods-<version>.zip` archive, the three folders sit directly at the archive root.
4. **Copy only those three folders** into your RimWorld `Mods/` directory (e.g., `.../RimWorld/Mods/`).
5. **Verify the resulting folder layout**:

```text
RimWorld/
└── Mods/
    ├── SpoilCheckDemoAlpha/
    │   ├── About/
    │   ├── LoadFolders.xml
    │   └── 1.7/
    ├── SpoilCheckDemoBeta/
    │   ├── About/
    │   ├── LoadFolders.xml
    │   └── 1.7/
    └── SpoilCheckDemoSynergy/
        ├── About/
        ├── LoadFolders.xml
        └── 1.7/
```

6. **Enable the mods in RimWorld**: activate **Harmony**, **Core**, **Spoil Check** (from Steam Workshop or manual install), and whichever demo mods you want to test.
7. **Run RimWorld's Auto-sort** so `Spoil Check` loads before the demo mods.
8. **Start a dedicated test save** (recommended).

### Important Notes

- **Do not copy the entire `Rimworld-SpoilCheck-main/` repository folder into `Mods/`** if you already installed Spoil Check from Steam Workshop, as that would create a duplicate copy of the framework. Copy **only** the folders from `DemoMods/`.
- The demo mods are **100% optional** and are not required to use Spoil Check with real compatible mods.
- Use a **dedicated test save** for trying the demos; you can disable them afterwards following standard RimWorld precautions when removing mods from an existing save.

---

## 4. Source Code & Tooling Access for Modders

### Getting the Full Repository

- **Direct ZIP download**: https://github.com/pgailloud/Rimworld-SpoilCheck/archive/refs/heads/main.zip
- **Git clone**:
  ```bash
  git clone https://github.com/pgailloud/Rimworld-SpoilCheck.git
  ```

### Where to Find Each Resource

- **Framework source code**: `Source/SpoilCheck/` (and optional GABS companion `Source/SpoilCheck.BridgeTools/`) — [browse on GitHub](https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Source)
- **Zero-reference public bridge**: `PublicBridge/SpoilCheckBridge.cs` — [view on GitHub](https://github.com/pgailloud/Rimworld-SpoilCheck/blob/main/PublicBridge/SpoilCheckBridge.cs)
- **Minimal compilable example**: `Examples/MinimalIntegration/` — [browse on GitHub](https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Examples/MinimalIntegration)
- **Three full demo integrations**: `DemoMods/` — [browse on GitHub](https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/DemoMods)
- **Shared XML manifest & text generator (MSBuild + CLI)**: `Tools/SpoilCheckTextGen/` — [browse on GitHub](https://github.com/pgailloud/Rimworld-SpoilCheck/tree/main/Tools/SpoilCheckTextGen)

### Building from Source (Actual Prerequisites)

- **Prerequisites**: **.NET 10.0 SDK**, a local **RimWorld 1.7** installation (providing `Assembly-CSharp.dll`, `UnityStubs.dll`, and `Waylith.dll`), and **Harmony** (`0Harmony.dll` when compiling the framework itself).
- Example command-line build (no hardcoded machine paths):
  ```powershell
  dotnet build Source/SpoilCheck/SpoilCheck.csproj -c Release -p:RimWorldDir="C:\path\to\RimWorld"
  ```
- To integrate Spoil Check into your own mod, you do **not** need `SpoilCheck.dll` or the framework source: fetch `PublicBridge/SpoilCheckBridge.cs` from GitHub (preferring a published Git tag when available), commit a copy into your own mod repository, and never reference a Steam Workshop folder. See the [Quick Start Guide](QuickStart.md) and [XML Manifest & Shared Generator](Manifest_And_Generator.md).

### Reminder: Keep Integration Optional

In your compatible mod's `About/About.xml`, reference Spoil Check **only** inside `<loadAfter>`:

```xml
<loadAfter>
  <!-- Preserve all of your existing loadAfter entries -->
  <li>Laurient.SpoilCheck</li>
</loadAfter>
```

- **Preserve** all existing `<loadAfter>` entries.
- **Never** declare `Laurient.SpoilCheck` in `<modDependencies>`.
- **Never** mark Spoil Check as a Steam Workshop Required Item for a compatible mod.
