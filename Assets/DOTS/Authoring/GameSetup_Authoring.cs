using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

// The one settings component in the subscene (on the AsteroidField object). It points at the two settings
// assets and bakes them, so the subscene never needs opening to change a setting:
//   Game Setup     player faction and start, the asteroid field, mining, ships, pirates, engine flames
//   Build Catalog  costs, build times, faction tuning, repair rules, building and bot prefabs
// Edit both in Tools > Spacey > Game Setup. Empty slots use Assets/Settings/GameSetup.asset and
// Assets/Settings/BuildCatalog.asset. Changing either asset re-bakes the subscene by itself.
public class GameSetup_Authoring : MonoBehaviour
{
    [Tooltip("Empty = " + GameSetup.DefaultPath)]
    public GameSetup gameSetup;
    [Tooltip("Empty = " + BuildCatalogSettings.DefaultPath)]
    public BuildCatalogSettings buildCatalog;

    public static GameSetup Resolve(GameSetup assigned)
    {
#if UNITY_EDITOR
        if (assigned == null)
            assigned = UnityEditor.AssetDatabase.LoadAssetAtPath<GameSetup>(GameSetup.DefaultPath);
#endif
        return assigned;
    }
}

// ---------------------------------------------------------------- asteroid field, mining, layers, ore
class AsteroidField_Baker : Baker<GameSetup_Authoring>
{
    public override void Bake(GameSetup_Authoring setup)
    {
        GameSetup a = GameSetup_Authoring.Resolve(setup.gameSetup);
        if (a == null)
        {
            Debug.LogWarning("GameSetup: no Game Setup asset (Tools > Spacey > Game Setup makes one); no field will be made.");
            return;
        }
        DependsOn(a);
        Entity entity = GetEntity(TransformUsageFlags.None);

        AddComponent(entity, new AsteroidFieldConfig
        {
            seed = a.seed == 0 ? 1u : a.seed,
            mapRadius = a.mapRadius,
            hexSize = math.max(10f, a.hexSize),
            grixHome = a.grixHome,
            postibuleHome = a.postibuleHome,
            fernmarkHome = a.fernmarkHome,
            newbieZoneRadius = a.newbieZoneRadius,
            starterRingRadius = a.starterRingRadius,
            starterAsteroidsPerHex = math.max(3, a.starterAsteroidsPerHex),
            wildAsteroidsPerHex = new int2(a.wildAsteroidsPerHex.x, a.wildAsteroidsPerHex.y),
            radiusRange = a.radiusRange,
            spinRange = a.spinDegreesPerSecond,
            playerFaction = a.playerFaction,
            playerStartSlot = a.playerStartSlot
        });

        AddComponent(entity, new MiningConfig
        {
            oreDropChance = math.saturate(a.oreDropChance),
            orePerAsteroid = math.max(1, a.orePerAsteroid),
            oreScatterDistance = new float2(math.max(0f, a.oreScatterDistance.x), math.max(a.oreScatterDistance.x, a.oreScatterDistance.y)),
            oreScatterTime = math.max(0.01f, a.oreScatterTime),
            oreSpreadDegrees = math.clamp(a.oreSpreadDegrees, 0f, 180f)
        });

        LayerMatrixSettings matrix = a.layerMatrix;
#if UNITY_EDITOR
        if (matrix == null)
            matrix = UnityEditor.AssetDatabase.LoadAssetAtPath<LayerMatrixSettings>(LayerMatrixSettings.DefaultPath);
#endif
        if (matrix != null)
        {
            DependsOn(matrix);
            AddComponent(entity, matrix.ToMatrix());
        }
        else
        {
            AddComponent(entity, LayerMatrix.Default());
        }

        DynamicBuffer<OrePrefab> orePrefabs = AddBuffer<OrePrefab>(entity);
        for (int i = 0; i < AsteroidFieldRules.ResourceCount; i++)
        {
            GameObject ore = a.orePrefabs != null && i < a.orePrefabs.Length ? a.orePrefabs[i] : null;
#if UNITY_EDITOR
            if (ore == null)
                ore = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Ore/Ore_{(ResourceType)i}.prefab");
#endif
            if (ore == null)
                Debug.LogWarning($"AsteroidField: no ore prefab for {(ResourceType)i}; that ore won't appear.");
            else
                DependsOn(ore);
            orePrefabs.Add(new OrePrefab { prefab = ore != null ? GetEntity(ore, TransformUsageFlags.Dynamic) : Entity.Null });
        }

        DynamicBuffer<AsteroidVisualPrefab> prefabs = AddBuffer<AsteroidVisualPrefab>(entity);
        if (a.asteroidPrefabs == null)
            return;

        foreach (GameObject go in a.asteroidPrefabs)
        {
            if (go == null)
                continue;

            float radius = 1f;
            MeshFilter meshFilter = go.GetComponentInChildren<MeshFilter>();
            if (meshFilter != null && meshFilter.sharedMesh != null)
            {
                DependsOn(meshFilter.sharedMesh);
                Vector3 extents = meshFilter.sharedMesh.bounds.extents;
                Vector3 scale = meshFilter.transform.lossyScale;
                radius = Mathf.Max(extents.x * scale.x, Mathf.Max(extents.y * scale.y, extents.z * scale.z));
            }

            prefabs.Add(new AsteroidVisualPrefab
            {
                prefab = GetEntity(go, TransformUsageFlags.Dynamic),
                meshRadius = math.max(0.01f, radius)
            });
        }
    }
}

// ---------------------------------------------------------------- ships, pirates, engine flames
class GameLibrary_Baker : Baker<GameSetup_Authoring>
{
    public override void Bake(GameSetup_Authoring setup)
    {
        GameSetup a = GameSetup_Authoring.Resolve(setup.gameSetup);
        if (a == null)
            return; // the field baker already warned
        DependsOn(a);
        Entity entity = GetEntity(TransformUsageFlags.None);
        AddComponent<GameLibrary>(entity);
        DynamicBuffer<ShipPrefab> ships = AddBuffer<ShipPrefab>(entity);
        if (a.shipTypes != null)
            foreach (GameObject ship in a.shipTypes)
                if (ship != null)
                    ships.Add(new ShipPrefab { name = ship.name, prefab = GetEntity(ship, TransformUsageFlags.Dynamic) });

        BakePirates(a, entity);

        DynamicBuffer<EngineEffectPrefab> buffer = AddBuffer<EngineEffectPrefab>(entity);

        EngineEffectLibrary library = a.engineEffects;
#if UNITY_EDITOR
        if (library == null)
            library = UnityEditor.AssetDatabase.LoadAssetAtPath<EngineEffectLibrary>(EngineEffectLibrary.DefaultPath);
#endif
        if (library == null)
        {
            Debug.LogWarning("GameLibrary: no Engine Effect Library found; ships will have no flames.");
            return;
        }
        DependsOn(library);
        foreach (EngineEffectLibrary.Entry e in library.entries)
        {
            if (e.prefab == null)
                continue;
            buffer.Add(new EngineEffectPrefab
            {
                style = (byte)Mathf.Clamp(e.style, 0, 255),
                colour = e.colour,
                prefab = GetEntity(e.prefab, TransformUsageFlags.Dynamic)
            });
        }
    }

    private void BakePirates(GameSetup a, Entity entity)
    {
        DynamicBuffer<PiratePartyDef> parties = AddBuffer<PiratePartyDef>(entity);
        DynamicBuffer<PiratePartyShip> partyShips = AddBuffer<PiratePartyShip>(entity);

        PirateRoster roster = a.pirateRoster;
#if UNITY_EDITOR
        if (roster == null)
            roster = UnityEditor.AssetDatabase.LoadAssetAtPath<PirateRoster>(PirateRoster.DefaultPath);
#endif
        if (roster == null)
        {
            AddComponent(entity, new PirateSpawnConfig { enabled = false });
            return;
        }
        DependsOn(roster);
        AddComponent(entity, new PirateSpawnConfig
        {
            enabled = roster.enabled,
            firstWaveDelay = Mathf.Max(0f, roster.firstWaveDelay),
            waveInterval = Mathf.Max(5f, roster.waveInterval),
            spawnDistance = Mathf.Max(50f, roster.spawnDistance),
            maxAlive = Mathf.Max(1, roster.maxAlive)
        });

        foreach (PirateParty party in roster.parties)
        {
            if (party == null)
                continue;
            DependsOn(party);
            int start = partyShips.Length;
            foreach (PirateParty.ShipEntry ship in party.ships)
            {
                if (ship.prefab == null)
                    continue;
                if (ship.prefab.GetComponent<Pirate_Authoring>() == null)
                    Debug.LogWarning($"Pirate party {party.name}: {ship.prefab.name} has no Pirate_Authoring, so it won't fly or fight.");
                partyShips.Add(new PiratePartyShip
                {
                    prefab = GetEntity(ship.prefab, TransformUsageFlags.Dynamic),
                    min = Mathf.Max(0, ship.min),
                    max = Mathf.Max(ship.min, ship.max)
                });
            }
            if (partyShips.Length == start)
                continue; // no ships: can't appear
            parties.Add(new PiratePartyDef
            {
                name = party.name,
                weight = Mathf.Max(0f, party.chance),
                goal = party.goal,
                aggression = Mathf.Clamp01(party.aggression),
                lootGoal = Mathf.Max(0f, party.lootToLeave),
                formation = party.formation,
                spacing = Mathf.Max(0f, party.spacing),
                shipStart = start,
                shipCount = partyShips.Length - start
            });
        }
    }
}

// ---------------------------------------------------------------- build catalog
class BuildCatalog_Baker : Baker<GameSetup_Authoring>
{
    public override void Bake(GameSetup_Authoring setup)
    {
        BuildCatalogSettings a = setup.buildCatalog;
#if UNITY_EDITOR
        if (a == null)
            a = UnityEditor.AssetDatabase.LoadAssetAtPath<BuildCatalogSettings>(BuildCatalogSettings.DefaultPath);
#endif
        if (a == null)
        {
            Debug.LogWarning("GameSetup: no Build Catalog asset (Tools > Spacey > Game Setup makes one); nothing can be built.");
            return;
        }
        DependsOn(a);
        Entity entity = GetEntity(TransformUsageFlags.None);
        AddComponent(entity, new BuildCatalog
        {
            placementRange = a.placementRange,
            freeBuild = a.freeBuild,
            workerFactoryCost = a.workerFactoryCost,
            workerFactoryBuildTime = math.max(0.1f, a.workerFactoryBuildTime),
            workerFactoryRadius = math.max(1f, a.workerFactoryRadius),
            workerFactoryHealth = math.max(1f, a.workerFactoryHealth),
            storageCost = a.storageCost,
            storageBuildTime = math.max(0.1f, a.storageBuildTime),
            storageRadius = math.max(1f, a.storageRadius),
            storageHealth = math.max(1f, a.storageHealth),
            refineryCost = a.refineryCost,
            refineryBuildTime = math.max(0.1f, a.refineryBuildTime),
            refineryRadius = math.max(1f, a.refineryRadius),
            refineryHealth = math.max(1f, a.refineryHealth),
            generatorCost = a.generatorCost,
            generatorBuildTime = math.max(0.1f, a.generatorBuildTime),
            generatorRadius = math.max(1f, a.generatorRadius),
            generatorHealth = math.max(1f, a.generatorHealth),
            generatorRange = math.max(1f, a.generatorRange),
            powerPoleCost = a.powerPoleCost,
            powerPoleBuildTime = math.max(0.1f, a.powerPoleBuildTime),
            powerPoleRadius = math.max(1f, a.powerPoleRadius),
            powerPoleHealth = math.max(1f, a.powerPoleHealth),
            powerPoleRange = math.max(1f, a.powerPoleRange),
            powerRangeMultiplier = math.max(0.1f, a.powerRangeMultiplier),
            generatorOutput = math.max(0f, a.generatorOutput),
            watchtowerCost = a.watchtowerCost,
            watchtowerBuildTime = math.max(0.1f, a.watchtowerBuildTime),
            watchtowerRadius = math.max(1f, a.watchtowerRadius),
            watchtowerHealth = math.max(1f, a.watchtowerHealth),
            watchtowerPowerDraw = math.max(0f, a.watchtowerPowerDraw),
            watchtowerRange = math.max(5f, a.watchtowerRange),
            watchtowerFireInterval = math.max(0.05f, a.watchtowerFireInterval),
            watchtowerDamage = math.max(0f, a.watchtowerDamage),
            powerOutputMultiplier = math.max(0.1f, a.powerOutputMultiplier),
            workerBotCost = a.workerBotCost,
            workerBotTrainTime = math.max(0.1f, a.workerBotTrainTime),
            botSpeed = a.botSpeed,
            botTurnSpeed = math.radians(a.botTurnSpeedDegrees),
            botCargoCapacity = math.max(1f, a.botCargoCapacity),
            botCollectorRadius = a.botCollectorRadius,
            botMiningStandOff = a.botMiningStandOff,
            botGatherRadius = a.botGatherRadius,
            botFireInterval = math.max(0.05f, a.botFireInterval),
            botProjectileSpeed = a.botProjectileSpeed,
            botSelectRadius = a.botSelectRadius,
            botHealth = math.max(1f, a.botHealth),
            botScale = math.max(0.1f, a.botScale),
            startingResources = a.startingResources,
            gathererCost = a.gathererCost,
            gathererTrainTime = math.max(0.1f, a.gathererTrainTime),
            gathererCapacity = math.max(1f, a.gathererCapacity),
            gathererReach = math.max(10f, a.gathererReach),
            gathererSpeedFactor = math.clamp(a.gathererSpeedFactor, 0.2f, 1.5f)
        });

        DynamicBuffer<FactionTuning> tuning = AddBuffer<FactionTuning>(entity);
        if (a.factionTuning != null)
            foreach (FactionTuningSettings t in a.factionTuning)
                if (t != null)
                    tuning.Add(t.ToData());

        DynamicBuffer<RepairRule> repairRules = AddBuffer<RepairRule>(entity);
        DynamicBuffer<RepairProgress> repairProgress = AddBuffer<RepairProgress>(entity);
        if (a.repair != null)
            foreach (RepairSettings r in a.repair)
                if (r != null)
                {
                    repairRules.Add(r.ToData());
                    repairProgress.Add(new RepairProgress { faction = r.faction });
                }

        DynamicBuffer<FactionBuildingPrefab> buildings = AddBuffer<FactionBuildingPrefab>(entity);
        AddBuilding(buildings, BuildingId.WorkerFactory, CombatFaction.None, a.workerFactoryPrefab, "Assets/Prefabs/Worker Factory.prefab");
        AddBuilding(buildings, BuildingId.WorkerFactory, CombatFaction.Grix, a.grixWorkerFactory, "Assets/Prefabs/Grix/Tvornica - Worker Factory.prefab");
        AddBuilding(buildings, BuildingId.WorkerFactory, CombatFaction.Fernmark, a.fernmarkWorkerFactory, "Assets/Prefabs/Fernmark/Roboterstube - Worker Factory.prefab");
        AddBuilding(buildings, BuildingId.WorkerFactory, CombatFaction.PostibuleSanctuary, a.postibuleWorkerFactory, "Assets/Prefabs/Postibule Sanctuary/Robotkammare - Worker Factory.prefab");
        AddBuilding(buildings, BuildingId.Storage, CombatFaction.None, a.storagePrefab, "Assets/Prefabs/Storage Depot.prefab");
        AddBuilding(buildings, BuildingId.Storage, CombatFaction.Grix, a.grixStorage, "Assets/Prefabs/Grix/Skladiste - Storage Depot.prefab");
        AddBuilding(buildings, BuildingId.Refinery, CombatFaction.None, a.refineryPrefab, "Assets/Prefabs/Grix/Rafinerija - Refinery.prefab");
        AddBuilding(buildings, BuildingId.Refinery, CombatFaction.Grix, a.grixRefinery, "Assets/Prefabs/Grix/Rafinerija - Refinery.prefab");
        AddBuilding(buildings, BuildingId.Storage, CombatFaction.Fernmark, a.fernmarkStorage, "Assets/Prefabs/Fernmark/Lager - Storage Depot.prefab");
        AddBuilding(buildings, BuildingId.Refinery, CombatFaction.Fernmark, a.fernmarkRefinery, "Assets/Prefabs/Fernmark/Raffinerie - Refinery.prefab");
        AddBuilding(buildings, BuildingId.Storage, CombatFaction.PostibuleSanctuary, a.postibuleStorage, "Assets/Prefabs/Postibule Sanctuary/Forrad - Storage Depot.prefab");
        AddBuilding(buildings, BuildingId.Refinery, CombatFaction.PostibuleSanctuary, a.postibuleRefinery, "Assets/Prefabs/Postibule Sanctuary/Raffinaderi - Refinery.prefab");
        AddBuilding(buildings, BuildingId.Watchtower, CombatFaction.None, a.watchtowerPrefab, "Assets/Prefabs/Placeholders/Watchtower.prefab");
        // Power: no fallback (faction None), so factions without their own (the Grix) can't build them.
        AddBuilding(buildings, BuildingId.Generator, CombatFaction.Fernmark, a.fernmarkGenerator, "Assets/Prefabs/Fernmark/Kraftwerk - Power Generator.prefab");
        AddBuilding(buildings, BuildingId.Generator, CombatFaction.PostibuleSanctuary, a.postibuleGenerator, "Assets/Prefabs/Postibule Sanctuary/Kraftverk - Power Generator.prefab");
        AddBuilding(buildings, BuildingId.PowerPole, CombatFaction.Fernmark, a.fernmarkPowerPole, "Assets/Prefabs/Fernmark/Strommast - Relay.prefab");
        AddBuilding(buildings, BuildingId.Watchtower, CombatFaction.Fernmark, a.fernmarkWatchtower, "Assets/Prefabs/Fernmark/Wachturm - Watchtower.prefab");
        AddBuilding(buildings, BuildingId.Watchtower, CombatFaction.PostibuleSanctuary, a.postibuleWatchtower, "Assets/Prefabs/Postibule Sanctuary/Vakttorn - Watchtower.prefab");
        AddBuilding(buildings, BuildingId.Watchtower, CombatFaction.Grix, a.grixWatchtower, "Assets/Prefabs/Grix/Strazarnica - Watchtower.prefab");
        AddBuilding(buildings, BuildingId.PowerPole, CombatFaction.PostibuleSanctuary, a.postibulePowerPole, "Assets/Prefabs/Postibule Sanctuary/Rela - Relay Pylon.prefab");

        DynamicBuffer<FactionUnitPrefab> units = AddBuffer<FactionUnitPrefab>(entity);
        AddUnit(units, UnitId.WorkerBot, CombatFaction.Grix, a.grixWorkerBot, "Assets/Prefabs/Grix/Rudar - Mining Bot.prefab");
        AddUnit(units, UnitId.WorkerBot, CombatFaction.Fernmark, a.fernmarkWorkerBot, "Assets/Prefabs/Fernmark/Schurfer - Mining Bot.prefab");
        AddUnit(units, UnitId.WorkerBot, CombatFaction.PostibuleSanctuary, a.postibuleWorkerBot, "Assets/Prefabs/Postibule Sanctuary/Gravare - Mining Bot.prefab");
        AddUnit(units, UnitId.Gatherer, CombatFaction.Grix, a.grixGatherer, "Assets/Prefabs/Grix/Prijevoznik - Transport.prefab");
        AddUnit(units, UnitId.Gatherer, CombatFaction.Fernmark, a.fernmarkGatherer, "Assets/Prefabs/Fernmark/Sammler - Gatherer.prefab");
        AddUnit(units, UnitId.Gatherer, CombatFaction.PostibuleSanctuary, a.postibuleGatherer, "Assets/Prefabs/Postibule Sanctuary/Barare - Gatherer.prefab");

        GameObject bot = Resolve(a.workerBotPrefab, "Assets/Prefabs/Worker Bot.prefab");
        GameObject gatherer = Resolve(a.gathererPrefab, "Assets/Prefabs/Grix/Prijevoznik - Transport.prefab");
        AddComponent(entity, new WorkerBotPrefab
        {
            prefab = bot != null ? GetEntity(bot, TransformUsageFlags.Dynamic) : Entity.Null,
            gatherer = gatherer != null ? GetEntity(gatherer, TransformUsageFlags.Dynamic) : Entity.Null
        });
    }

    private void AddBuilding(DynamicBuffer<FactionBuildingPrefab> buffer, BuildingId id, CombatFaction faction,
                             GameObject assigned, string fallbackPath)
    {
        GameObject prefab = Resolve(assigned, fallbackPath);
        if (prefab == null)
            return;
        buffer.Add(new FactionBuildingPrefab
        {
            id = id,
            faction = faction,
            prefab = GetEntity(prefab, TransformUsageFlags.Dynamic)
        });
    }

    private void AddUnit(DynamicBuffer<FactionUnitPrefab> buffer, UnitId unit, CombatFaction faction,
                         GameObject assigned, string fallbackPath)
    {
        GameObject prefab = Resolve(assigned, fallbackPath);
        if (prefab == null)
            return;
        buffer.Add(new FactionUnitPrefab
        {
            unit = unit,
            faction = faction,
            prefab = GetEntity(prefab, TransformUsageFlags.Dynamic)
        });
    }

    private GameObject Resolve(GameObject assigned, string fallbackPath)
    {
        GameObject prefab = assigned;
#if UNITY_EDITOR
        if (prefab == null && !string.IsNullOrEmpty(fallbackPath))
            prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(fallbackPath);
#endif
        if (prefab != null)
            DependsOn(prefab);
        return prefab;
    }
}
