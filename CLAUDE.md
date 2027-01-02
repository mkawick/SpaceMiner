# Keldar Fields (SpaceMiner): notes for Claude

Mickey's space RTS in **Unity 6.7 LTS** (6000.7) with DOTS/Entities and URP. Three factions plus pirates:
- **Grix**: insect/crustacean hive, chitin, Croatian names and red/white/blue markings; no power grid
- **Fernmark**: steampunk (brass, iron, copper), German names
- **Postibule Sanctuary**: white enamel, blue, gold, aurora glow, Swedish names (`CombatFaction.PostibuleSanctuary`)

**Read `Docs/ProjectOverview.md` first**: the folder map, data flow, prefab pipeline, checklists and gotchas.

## Working rules
- Manual mode: ask before changing files, and say what you changed.
- Mickey commits and pushes himself. Suggest a commit message, and give git commands **one at a time**.
  If you do commit from the device: `git -c user.name=mkawick -c user.email=mkawick@fastmail.fm commit ...`
- Close Unity (or ask Mickey to) before moving or renaming files; move each file with its `.meta`.
  Many editor tools use hard-coded asset paths, so search the code for an old path after a move.
- C# files are **CRLF**; keep them that way (edit with a read-modify-write that preserves line endings).
- Git LFS is on. "Modified" images after a branch switch are usually LFS phantoms, not real changes.
- **Every new unit or building needs info-panel support** (`Assets/GameSystems/UI/InfoPanel.cs`): name, stats,
  what it is doing, repair, power and queue where they apply, in all three faction skins
  (Faktaruta / Datenblatt / Podaci). Remind Mickey when adding one. The other checklist items are in the overview.
- Colour palette for new UI and effects: #CCE8CC, #F6EFEE, #E17633, #CC8CC8, #671351 (black allowed).
  Info-panel value colours: health light green, cargo tan, power yellow, level orchid, warnings orange.
- Mickey dictates: "Keldar" may arrive as "Caldar" or "calendar".

## Where things are (short version)
- Simulation: `Assets/DOTS` (data in `Buildings/*Types.cs`, `BuildCatalog.cs`; bakers in `Authoring`; systems in `Systems`).
- Presentation: `Assets/GameSystems/{Core,UI,Effects,Input}`, self-attaching MonoBehaviours (IMGUI).
- Settings: `Assets/Settings/GameSetup.asset` and `BuildCatalog.asset`, edited in **Tools > Spacey > Game Setup**,
  baked by `GameSetup_Authoring` in `Assets/Scenes/SetupGameScene/AsteroidFieldSubScene.unity`. New settings go
  in these assets, not in the subscene.
- Main scene: `Assets/Scenes/MainGameScene.unity` (loads AsteroidFieldSubScene and SubScene/PlayerSpawnSubScene).
- Prefabs: `Assets/Prefabs/<Faction>/`, built from `Assets/Models/<Faction>/` with **Tools > Spacey > Build <Faction> Prefabs**.
  Shared materials: `Assets/Materials/` (TeamColour.mat).
- Art sources: `ArtSource/<Faction>/` (Blender .blend files, Python build scripts in `Scripts/`, renders in `Previews/`).

## Model conventions (Blender, Z up, front = -Y)
- `Spin_X_/Spin_Y_/Spin_Z_<name>` turn (MechanicalParts_Authoring); `Piston_*`; `Blink_Lights`
- `Lamp_On` / `Lamp_Off`: power status lamp (PowerLamp_Authoring)
- `CargoLight_NN_On/_Off`: cargo-hold lights, front to back (CargoLights_Authoring)
- `Vent` / `Vent_*`: smoke stack points (SmokeVents_Authoring, refineries)
- Sockets: `Engines/*`, `Thrusters/*`, `FiringPoints/FiringPoint`, `DockPoints/*`, `LinkPoint`
- Materials are matched by name to `Assets/Models/<Faction>/Materials` (`Grix_*`, `Fern_*`, `Post_*`) and
  the shared `Assets/Materials/TeamColour.mat`.

## Keys
- B: build wheel (click a slot, or hold B and release on one); T: train a miner at the selected factory; Esc: clear selection
- F6: milestone timer; F8: training drones; F9: pirate wave (Bot Config switches needed for F8/F9)
