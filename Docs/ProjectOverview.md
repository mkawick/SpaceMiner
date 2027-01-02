# Keldar Fields: project overview

The technical map of the Unity project: where things live, how data flows, how faction art becomes game objects, and the traps to know about. For the pitch, see the [README](../README.md).

*Last checked against the project: January 2027, Unity 6.7 LTS.*

---

## 1. Stack

| | |
|---|---|
| Engine | Unity 6.7 LTS (6000.7), Mono scripting (CoreCLR comes with Unity 7) |
| Rendering | URP 17, Entities Graphics |
| Simulation | Entities (ECS), Unity Physics, Burst; `ISystem` throughout (no `Entities.ForEach`, Aspects or managed components) |
| UI | IMGUI (`OnGUI`) MonoBehaviours |
| Input | Input System (`InputControls.inputactions`) plus a few direct key reads |
| Source control | Git + Git LFS (images, models, audio, `.unitypackage`, `.zip`) |

---

## 2. Where things live

```
Assets/
  DOTS/                    Simulation: ECS data, bakers and systems
    Authoring/             Bakers (MonoBehaviour → ECS components), e.g. GameSetup_Authoring, SmokeVents_Authoring
    Buildings/             Building/unit data: BuildingTypes, BuildCatalog, PowerTypes, TurretTypes,
                           RepairTypes, BuildingVisuals, UnitTypes
    Combat/ Effects/ Field/ Pirates/ Session/ Storage/    Data (and a few systems) per feature
    Settings/              The ScriptableObject classes behind the two settings assets
    Systems/               Most ISystems (*_Dots.cs): building, workers, gatherers, power, turrets, repair…
  GameSystems/             Presentation: managed MonoBehaviours that read the ECS world
    Core/                  GameSession, GameEcs (ECS access helpers), BotConfig, FactionNames, ResourceInfo, ChaseCamera
    UI/                    InfoPanel, RadialBuildMenu, StorageScreen, HUDs, MinimapOverlay, MilestoneTimer, GLDraw
    Effects/               RefinerySmoke, PowerArcs, TurretBeams, HexGridBackground
    Input/                 GameInput, SelectionController, InputControls (.inputactions + generated .cs)
  Editor/                  Tools > Spacey menu: FactionPrefabBuilder, Game Setup window, Pirate Roster, Layer Matrix…
  Settings/                GameSetup.asset, BuildCatalog.asset, EngineEffectLibrary, LayerMatrix,
                           Pirates/ rosters, URP and volume profiles
  Scenes/                  MainGameScene (the game), SetupGameScene/ (subscenes), Prefab workbench
  Prefabs/                 Fernmark/, Grix/, Postibule Sanctuary/ (built by the prefab builder),
                           Ore/, Placeholders/ (no-faction fallbacks), Ships/ (ship templates, PropulsionSetup)
  Models/                  Fernmark/, Grix/, Postibule/ (FBX + Materials/) and third-party packs
  Materials/               Shared materials: TeamColour, Ore/, Grid/, Effects/
  Shaders/                 FactionLights, HexGrid
  Skyboxes/ Audio/ Plugins/   Sky, sound (Sci-Fi Sound Pack for future SFX), vFolders + MightyDevOps (editor tools)
ArtSource/<Faction>/       Blender .blend files, Python build scripts (Scripts/), renders (Previews/)
Docs/                      This file
ParkedAssets.md            Packs removed during cleanup and where to get them back
CLAUDE.md                  Working notes for AI coding sessions
```

---

## 3. How data flows

```
Tools > Spacey > Game Setup
        │ edits
        ▼
Settings/GameSetup.asset  +  Settings/BuildCatalog.asset        (ScriptableObjects)
        │ baked by GameSetup_Authoring on the AsteroidField object
        ▼
SetupGameScene/AsteroidFieldSubScene  ──►  ECS singletons (BuildCatalog, field config, rules, prefab lists)
SetupGameScene/SubScene/PlayerSpawnSubScene  ──►  the player ship spawner
        │
        ▼
ISystems in DOTS/ (simulation)  ◄── requests (BuildRequest, TrainRequest…) ──  GameSystems/ (UI, input)
        │                                                                          ▲
        └───────────── ECS world state (read through GameEcs helpers) ────────────┘
```

- **Settings live in the two assets**, not in the subscene. Change an asset and the subscene rebakes.
- **`MainGameScene` loads both subscenes.** If the player ship doesn't appear, select the subscene once so it bakes.
- **UI never changes simulation state directly.** It adds request components that the systems act on.
- **The UI scripts attach themselves at play** (`RuntimeInitializeOnLoadMethod`, "AttachOnPlay"), so they aren't objects in the scene. Inspector tweaks made in play mode are lost when it stops.

---

## 4. The faction art pipeline

1. Models are built in Blender (`ArtSource/<Faction>/`, often by Python scripts), Z up, front = −Y, and exported as FBX to `Assets/Models/<Faction>/`.
2. **Tools > Spacey > Build All Faction Prefabs** (`Editor/FactionPrefabBuilder.cs`) makes `Prefabs/<Faction>/<Name> - <Role>.prefab` for each item:
   - an empty root (the game moves and turns it) with the FBX as a child named `Model`, still linked, so re-exporting updates it
   - materials remapped by name: the faction's `Materials/` (`Grix_*`, `Fern_*`, `Post_*`), then the shared `Assets/Materials/TeamColour.mat`
   - authoring components added according to the item's flags
   - existing prefabs kept, so hand edits survive

**Naming conventions in the model, and what they become:**

| Object name | Flag | Becomes |
|---|---|---|
| `Spin_X_*`, `Spin_Y_*`, `Spin_Z_*`, `Piston_*`, `Blink_Lights` | `mech` | Animated parts (MechanicalParts) |
| `Lamp_On` / `Lamp_Off` | `lamp` | Power status lamp |
| `LinkPoint` | `power` | Where power arcs attach |
| `FiringPoints/FiringPoint` | `turret` | Turret muzzle |
| `CargoLight_NN_On` / `_Off` | `cargo` | Cargo-hold lights, front to back |
| `Vent`, `Vent_*` | `smoke` | Smoke stack points (refineries) |
| `Engines/*`, `Thrusters/*` | `bot` / `ship` | Engine flame sockets |
| `DockPoints/*` | | Reserved for docking (not used in code yet) |

Ships also copy their gameplay components from `Prefabs/Ships/PlayerStartShip.prefab`.

---

## 5. Checklists

**A new building**
- [ ] `BuildingId` in `DOTS/Buildings/BuildingTypes.cs`
- [ ] Cost, build time, health, radius and power draw in `BuildCatalogSettings` / `BuildCatalog`
- [ ] A prefab slot per faction in `BuildCatalogSettings.BuildingPrefabs()`, plus a fallback in `Prefabs/Placeholders/`
- [ ] Faction names in `GameSystems/Core/FactionNames.cs`
- [ ] A prefab-builder item per faction, with the right flags
- [ ] A slot in `RadialBuildMenu.BuildSlots()`
- [ ] **Info-panel support** in `GameSystems/UI/InfoPanel.cs`, in all three skins (Faktaruta / Datenblatt / Podaci)

**A new unit**
- [ ] `UnitId` and `UnitRules` (factory list, costs) in `DOTS/Buildings/UnitTypes.cs`
- [ ] Prefabs per faction in `GameSetup_Authoring` (`AddUnit`) and `BuildCatalogSettings`
- [ ] Faction names, a prefab-builder item (`bot` flag for flames)
- [ ] **Info-panel support**

**A new faction**
- [ ] `CombatFaction` value; `PowerRules.UsesPower`
- [ ] `Models/<F>/`, `Prefabs/<F>/`, `ArtSource/<F>/`, a material prefix
- [ ] An item list and menu entry in `FactionPrefabBuilder`
- [ ] Names in `FactionNames`, an info-panel skin, a smoke colour in `RefinerySmoke`

---

## 6. Conventions and gotchas

- **C# files use CRLF line endings.** Keep them when editing.
- **Move or rename assets inside Unity** (or move each file together with its `.meta`). Many editor tools also use **hard-coded asset paths** (the prefab builder, fallback prefabs, TeamColour), so search the code for the old path after a move.
- **Git LFS:** run `git lfs install` once per machine. Images committed before the LFS rules can show as "modified" after switching branches even though nothing changed. `git reset --hard <branch>` or a plain merge sorts it out. A one-time `git add --renormalize .` would end this; check the GitHub LFS quota first.
- **Editor-only code:** some fallback prefab lookups and the placement ghost load assets through `AssetDatabase`. That's fine in the editor, but it needs replacing before a standalone build.
- **Known harmless console noise:** "Renderer … was not converted" (ProBuilder thruster markers, see below), one PyroParticles serialization warning, and the spawner's bake log.
- **The build wheel logs every pick** (`[Build menu] picked slot N by click/B release`) in the editor.
- **Milestone CSVs** are written to `Logs/Milestones/` when play stops (F6 shows the timer).
- **Debug keys:** F8 spawns training drones and F9 sends a pirate wave (both need their switches on in Bot Config).

---

## 7. Known debt

| Item | Why it matters |
|---|---|
| **Assembly definitions** (simulation / presentation / editor) | Faster compiles and enforced layering for the server. Blocked by a two-way dependency: `BotConfig`, `GameEcs` and `FactionNames` in GameSystems are used by DOTS code. Move those down first. |
| **Bootstrap prefab** for the self-attaching UI scripts | Makes them visible and tunable in the scene. Needs a three-faction playtest. |
| **ProBuilder thruster markers** in `PropulsionSetup` and two ship prefabs | The cause of the "not converted" warnings. Replace with empty transforms, then remove ProBuilder. |
| **StarSparrow hull** inside `PlayerStartShip` | The base of all three player ships. Check whether it still renders; remove before dropping the pack. |
| **Postibule name** | Under review. It appears in code paths, folder names and prefab names. |
| **Leftover demo scenes** in Robot Orb, Spaceships and StarSparrow | Clutter only. |
| **4K asteroid textures** | About 150 MB of video memory for small rocks. Try 2K caps. |
| **vFolders** reads Unity internals by reflection | Broke on 6.7 (fixed by the vendor update). Expect the same on Unity 7. |
| **IMGUI UI** | Fine for the prototype. UI Toolkit is the long-term option. |
