# Keldar Fields (SpaceMiner) — notes for Claude

Mickey's space RTS in Unity 6 (6000.6) with DOTS/Entities and URP. Three factions plus pirates:
- **Grix**: insect/crustacean hive, chitin, Croatian names and red/white/blue markings
- **Fernmark**: steampunk (brass, iron, copper), German names
- **Postibule Sanctuary**: white enamel, blue, gold, aurora glow, Swedish names (`CombatFaction.PostibuleSanctuary`)

## Working rules
- Manual mode: ask before changing files, and say what you changed.
- Mickey commits and pushes himself. Suggest a commit message when work is ready.
  If you do commit from the device: `git -c user.name=mkawick -c user.email=mkawick@fastmail.fm commit ...`
- **Every new unit or building needs info-panel support** (`Assets/GameSystems/InfoPanel.cs`): name, stats,
  what it is doing, repair, power and queue where they apply, in all three faction skins
  (Faktaruta / Datenblatt / Podaci). Remind Mickey when adding one.
- Also for a new unit or building: faction names in `FactionNames.cs`, a Build Catalog slot per faction,
  a prefab-builder item, and Lv/upgrade info once the tech tree exists.
- Colour palette for new UI and effects: #CCE8CC, #F6EFEE, #E17633, #CC8CC8, #671351 (black allowed).
  Info-panel value colours: health light green, cargo tan, power yellow, level orchid, warnings orange.

## Where things are
- Code: `Assets/DOTS` (components in `Buildings/BuildingTypes.cs`, bakers in `Authoring`, systems in `Systems`),
  managed UI and helpers in `Assets/GameSystems`, editor tools in `Assets/Editor`.
- Game settings live in two assets, edited in **Tools > Spacey > Game Setup** (player faction and Free Build
  pinned at the top), no need to open the subscene:
  - `Assets/Settings/GameSetup.asset` (`GameSetup`): player faction and start, asteroid field, mining, ship
    types, pirate roster, engine effects
  - `Assets/Settings/BuildCatalog.asset` (`BuildCatalogSettings`): costs, build times, faction tuning, repair
    rules, building and bot prefabs
  - The subscene (`Assets/Scenes/SetupGameScene/AsteroidFieldSubScene.unity`) has one `GameSetup_Authoring`
    on its AsteroidField object that bakes both; changing an asset re-bakes it. New settings go in these
    assets, not in the subscene.
- Prefabs: `Assets/Prefabs/<Faction>/`, built from FBXs in `Assets/Models/<Faction>/` with
  **Tools > Spacey > Build <Faction> Prefabs** (`Assets/Editor/FactionPrefabBuilder.cs`).
- Art sources: `ArtSource/<Faction>/` (Blender .blend files, Python build scripts in `Scripts/`, renders in `Previews/`).

## Model conventions (Blender, Z up, front = -Y)
- `Spin_X_/Spin_Y_/Spin_Z_<name>` turn (MechanicalParts_Authoring); `Piston_*`; `Blink_Lights`
- `Lamp_On` / `Lamp_Off`: power status lamp (PowerLamp_Authoring)
- `CargoLight_NN_On/_Off`: cargo-hold lights, front to back (CargoLights_Authoring)
- Sockets: `Engines/*`, `Thrusters/*`, `FiringPoints/FiringPoint`, `DockPoints/*`, `LinkPoint`
- Materials are matched by name to `Assets/Models/<Faction>/Materials` (`Grix_*`, `Fern_*`, `Post_*`) and
  the shared `Assets/Models/Materials/TeamColour.mat`.

## Keys
- F9: send a pirate wave (Bot Config: Pirates and Pirate Hotkey on)
- F6: milestone timer panel; T: train a miner at the selected factory; B: build menu; Esc: clear selection
