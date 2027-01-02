# Keldar Fields

**A space RTS set in the Keldar, a vast, shifting asteroid field where three very different civilisations mine, build and fight for the richest rocks.**

![Fernmark base with power grid](https://marbleheads.games/images/v5-fernmark-grid.jpg)

Fly your command ship into the field, set up mining bots, build a base, power it, defend it from pirate raiders, and push outward to where the ore gets richer and the danger gets worse. Keldar Fields is being built toward a **persistent multiplayer** world: think three empires sharing one living map, as in PlanetSide 2, with the base-building and economy of a classic RTS.

Made by [MarbleHeads](https://marbleheads.games), a small group of veterans with 45 shipped titles between us, including *Freelancer*, *Age of Empires*, *PlanetSide 2*, *Titanfall 2* and *WildStar*.

---

## Three factions, three ways to play

In the spirit of StarCraft's races, each faction shares the same goals but gets there differently: its own look, economy, power and style of defence. Each even names its buildings and units in its own language.

### 🐝 Grix: the hive
Insect and crustacean builders: chitin shells, colony-like hives and swarms of small worker-bee transports. **The Grix need no power grid.** Their ships carry their own generators and their buildings run without a grid, so they can expand anywhere. They win on numbers and cunning, with projectile and missile weapons.
*Croatian names: Rudar (miner), Tvornica (factory), Strazarnica (watchtower), Vilin Konjic (the command ship, "dragonfly").*

### ⚙️ Fernmark: the foundry
Steampunk meets biomechanics: brass, iron and copper, turning gears, pistons, smoking refineries and tiny red aviation lights. **Fernmark runs on power**: generators and power masts feed their energy-hungry plasma weapons. Tough, armoured, industrial.
*German names: Schurfer (miner), Roboterstube (factory), Kraftwerk (generator), Wachturm (watchtower), Sperber (the command ship, "sparrowhawk").*

### ✨ Postibule Sanctuary: the sanctuary
White enamel, blue and gold, halos and aurora glow: Nordic modern with a hint of the longship. **Postibule also builds a power grid**, with relay pylons linking generators to everything that needs energy. Their strength is shields.
*Swedish names: Gravare (miner), Robotkammare (factory), Kraftverk (generator), Vakttorn (watchtower), Svala (the command ship, "swallow").*

| | Grix | Fernmark | Postibule |
|---|---|---|---|
| Power | Self-powered | Generators + power masts | Generators + relay pylons |
| Style | Numbers, cunning | Armour, plasma | Shields |
| Weapons | Projectiles, missiles | Plasma | In design |

---

## What's in the prototype today

- A procedurally generated asteroid field: 13,000+ asteroids over 3,000 hex sectors, drifting and mineable
- Seven resources: iron, copper, silicate, carbon, gold, ice and rare **Fermite**
- Mining bots and gatherers that work on their own and haul ore home
- A radial build menu with a transparent placement ghost
- Working power grids with animated power arcs (Fernmark and Postibule)
- Refineries with smoke stacks, watchtowers that shoot back, and repairs
- Pirate raiding parties (Raiders, Scavengers, Slavers)
- Faction-skinned info panels, a minimap, resource HUD and milestone timer

![Postibule power generator](https://marbleheads.games/images/v5-postibule-kraftverk.jpg)
![Grix base](https://marbleheads.games/images/v5-grix-base.jpg)

**Coming next:** refining upgrades and the tech tree, building damage and fire, the Keldar's richer (and deadlier) outer regions, and the authoritative multiplayer server.

---

## Running it

1. Install **Unity 6.7 LTS** (6000.7) with Git LFS enabled (`git lfs install`), then clone this repo.
2. Open the project and load `Assets/Scenes/MainGameScene.unity`.
3. Pick your faction in **Tools > Spacey > Game Setup** (save the asset).
4. First time only: **Tools > Spacey > Build All Faction Prefabs**.
5. Press Play.

**Controls:** WASD / arrows to fly, Q/E to rotate, Space to fire, 1–3 to pick a weapon, Tab to cycle targets.
**B** opens the build wheel (click a building, then click to place; hold Shift to place several). **T** trains a miner at the selected factory, **O** expands the worker panel, **+ / −** zoom the minimap, **Ins / Del** tilt the camera, **F6** shows milestones, **Esc** clears the selection.

For how the project is put together, see **[Docs/ProjectOverview.md](Docs/ProjectOverview.md)**.

---

## Join us

We're looking for experienced contributors, especially **3D artists** (space stations, worker facilities, faction ships) and **gameplay / network programmers**.
Come say hello on [Discord](https://discord.gg/FNbmzB2BF) or at [marbleheads.games](https://marbleheads.games).
