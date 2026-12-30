using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

// One faction's differences from the shared numbers below: multipliers, 1 = the shared value.
[System.Serializable]
public class FactionTuningSettings
{
    public CombatFaction faction;
    [Header("Mining bots")]
    [Tooltip("Above 1 = shoots more slowly, so mines more slowly")]
    public float minerFireInterval = 1f;
    [Tooltip("Ore each miner carries per trip (fewer, bigger trips are a real advantage)")]
    public float minerCargo = 1f;
    public float minerTrainTime = 1f;
    public float minerCost = 1f;
    public float minerHealth = 1f;
    [Header("Gatherers")]
    public float gathererCapacity = 1f;
    public float gathererTrainTime = 1f;
    public float gathererCost = 1f;
    [Header("Buildings (all, then per building on top)")]
    public float buildTime = 1f;
    public float buildingCost = 1f;
    public float buildingHealth = 1f;
    public float factoryCost = 1f;
    public float storageCost = 1f;
    public float refineryCost = 1f;
    public float generatorCost = 1f;
    public float relayCost = 1f;
    public float relayBuildTime = 1f;
    [Header("Power")]
    [Tooltip("Generator output")]
    public float generatorOutput = 1f;

    public FactionTuning ToData() => new FactionTuning
    {
        faction = faction,
        minerFireInterval = Clamp(minerFireInterval), minerCargo = Clamp(minerCargo), minerTrainTime = Clamp(minerTrainTime),
        minerCost = Clamp(minerCost), minerHealth = Clamp(minerHealth),
        gathererCapacity = Clamp(gathererCapacity), gathererTrainTime = Clamp(gathererTrainTime), gathererCost = Clamp(gathererCost),
        buildTime = Clamp(buildTime), buildingCost = Clamp(buildingCost), buildingHealth = Clamp(buildingHealth),
        factoryCost = Clamp(factoryCost), storageCost = Clamp(storageCost), refineryCost = Clamp(refineryCost),
        generatorCost = Clamp(generatorCost), relayCost = Clamp(relayCost), relayBuildTime = Clamp(relayBuildTime),
        generatorOutput = generatorOutput > 0f ? generatorOutput : 1f // 0 = an entry saved before this field existed
    };

    private static float Clamp(float v) => Mathf.Max(0.05f, v);
}

// One faction's way of repairing its buildings (see RepairMethod). Rates are health per second.
[System.Serializable]
public class RepairSettings
{
    public CombatFaction faction;
    public RepairMethod method;
    [Tooltip("Health per second, before repair upgrades and bought boosts")]
    public float rate = 5f;
    [Tooltip("Each repair upgrade level adds this fraction of the rate (0.25 = +25% per level)")]
    public float perUpgradeLevel = 0.25f;
    [Tooltip("Seconds after the last hit before repair starts")]
    public float delayAfterHit = 5f;
    [Tooltip("Crew only: resources used per 100 health mended")]
    public ResourceCost costPer100Health;
    [Tooltip("Power Restore only: extra power drawn from the grid while repairing")]
    public float powerDraw;

    public RepairRule ToData() => new RepairRule
    {
        faction = faction,
        method = method,
        rate = Mathf.Max(0f, rate),
        perLevel = Mathf.Max(0f, perUpgradeLevel),
        delay = Mathf.Max(0f, delayAfterHit),
        costPer100 = costPer100Health,
        powerDraw = Mathf.Max(0f, powerDraw)
    };
}

// Put one of these in the subscene (the AsteroidField object is a good place).
// Holds build costs, timings and the building / bot prefabs for each faction.
public class BuildCatalog_Authoring : MonoBehaviour
{
    [Header("Faction tuning")]
    [Tooltip("Each faction's multipliers on the shared numbers below. A faction missing from the list uses the shared numbers as they are")]
    public FactionTuningSettings[] factionTuning =
    {
        new FactionTuningSettings { faction = CombatFaction.Grix },
        new FactionTuningSettings { faction = CombatFaction.Fernmark },
        // Postibule: weak early (slower, fragile miners, careful builders), but bigger loads and a cheap grid.
        new FactionTuningSettings
        {
            faction = CombatFaction.PostibuleSanctuary,
            minerFireInterval = 1.15f, minerCargo = 1.2f, minerTrainTime = 1.3f, minerHealth = 0.8f,
            buildTime = 1.1f, storageCost = 0.9f, generatorCost = 0.9f, relayCost = 0.8f, relayBuildTime = 0.75f
        },
    };

    [Header("Repair")]
    [Tooltip("How each faction repairs damaged buildings. A faction missing from the list doesn't repair. " +
             "Bought repair boosts (+10% each) are not set here: players buy them in game")]
    public RepairSettings[] repair =
    {
        new RepairSettings { faction = CombatFaction.Grix, method = RepairMethod.Regrow, rate = 2f, perUpgradeLevel = 0.25f, delayAfterHit = 8f },
        new RepairSettings
        {
            faction = CombatFaction.Fernmark, method = RepairMethod.Crew, rate = 12f, perUpgradeLevel = 0.25f, delayAfterHit = 4f,
            costPer100Health = new ResourceCost { iron = 10, copper = 4 }
        },
        new RepairSettings
        {
            faction = CombatFaction.PostibuleSanctuary, method = RepairMethod.PowerRestore, rate = 6f, perUpgradeLevel = 0.25f,
            delayAfterHit = 5f, powerDraw = 30f
        },
    };

    [Header("Start")]
    [Tooltip("Resources the player starts with (each must fit the 200 of built-in storage)")]
    public ResourceCost startingResources = new ResourceCost { iron = 100, silicate = 40, copper = 30 };

    [Header("General")]
    [Tooltip("Buildings must be placed within this distance of the player's ship")]
    public float placementRange = 60f;
    [Tooltip("Testing: ignore costs and build instantly")]
    public bool freeBuild = true;

    [Header("Worker Factory")]
    public ResourceCost workerFactoryCost = new ResourceCost { iron = 60, silicate = 40, copper = 20 };
    public float workerFactoryBuildTime = 15f;
    [Tooltip("Footprint radius, used for placement and clicking")]
    public float workerFactoryRadius = 10f;
    public float workerFactoryHealth = 500f;
    [Tooltip("Used when a faction has no prefab of its own. Empty = Assets/Prefabs/Worker Factory.prefab")]
    public GameObject workerFactoryPrefab;
    [Tooltip("Empty = Assets/Prefabs/Grix/Tvornica - Worker Factory.prefab")]
    public GameObject grixWorkerFactory;
    [Tooltip("Empty = Assets/Prefabs/Fernmark/Roboterstube - Worker Factory.prefab")]
    [UnityEngine.Serialization.FormerlySerializedAs("fairwayWorkerFactory")] public GameObject fernmarkWorkerFactory;
    [Tooltip("Empty = Assets/Prefabs/Postibule Sanctuary/Robotkammare - Worker Factory.prefab")]
    public GameObject postibuleWorkerFactory;

    [Header("Storage Depot")]
    [Tooltip("Unlocks 2,000 of block storage (upgradeable from the Storage screen)")]
    public ResourceCost storageCost = new ResourceCost { iron = 80, silicate = 60, carbon = 30 };
    public float storageBuildTime = 12f;
    public float storageRadius = 8f;
    public float storageHealth = 400f;
    [Tooltip("Empty = Assets/Prefabs/Storage Depot.prefab")]
    public GameObject storagePrefab;
    [Tooltip("Empty = Assets/Prefabs/Grix/Skladiste - Storage Depot.prefab")]
    public GameObject grixStorage;
    [Tooltip("Empty = Assets/Prefabs/Fernmark/Lager - Storage Depot.prefab")]
    [UnityEngine.Serialization.FormerlySerializedAs("fairwayStorage")] public GameObject fernmarkStorage;
    [Tooltip("Empty = Assets/Prefabs/Postibule Sanctuary/Forrad - Storage Depot.prefab")]
    public GameObject postibuleStorage;

    [Header("Refinery")]
    [Tooltip("Turns ore into steel plates (iron + carbon) and hydrogen (ice). Refining itself comes next")]
    public ResourceCost refineryCost = new ResourceCost { iron = 100, silicate = 50, carbon = 30 };
    public float refineryBuildTime = 15f;
    public float refineryRadius = 10f;
    public float refineryHealth = 450f;
    [Tooltip("Used when a faction has no refinery of its own. Empty = the Grix Rafinerija for now")]
    public GameObject refineryPrefab;
    [Tooltip("Empty = Assets/Prefabs/Grix/Rafinerija - Refinery.prefab")]
    public GameObject grixRefinery;
    [Tooltip("Empty = Assets/Prefabs/Fernmark/Raffinerie - Refinery.prefab")]
    [UnityEngine.Serialization.FormerlySerializedAs("fairwayRefinery")] public GameObject fernmarkRefinery;
    [Tooltip("Empty = Assets/Prefabs/Postibule Sanctuary/Raffinaderi - Refinery.prefab")]
    public GameObject postibuleRefinery;

    [Header("Power Generator (Fernmark and Postibule only)")]
    [Tooltip("Powers relays and buildings within Generator Range")]
    public ResourceCost generatorCost = new ResourceCost { iron = 120, copper = 60, silicate = 40 };
    public float generatorBuildTime = 20f;
    public float generatorRadius = 10f;
    public float generatorHealth = 500f;
    [Tooltip("How far the generator sends power (before tech upgrades)")]
    public float generatorRange = 40f;
    [Tooltip("Empty = Assets/Prefabs/Fernmark/Kraftwerk - Power Generator.prefab")]
    public GameObject fernmarkGenerator;
    [Tooltip("Empty = Assets/Prefabs/Postibule Sanctuary/Kraftverk - Power Generator.prefab")]
    public GameObject postibuleGenerator;

    [Header("Relay (Fernmark and Postibule only)")]
    [Tooltip("Passes power on when a generator or another connected relay is in range")]
    public ResourceCost relayCost = new ResourceCost { iron = 30, copper = 20 };
    public float relayBuildTime = 8f;
    public float relayRadius = 4f;
    public float relayHealth = 150f;
    [Tooltip("How far a relay sends power (before tech upgrades)")]
    public float relayRange = 40f;
    [Tooltip("Empty = Assets/Prefabs/Fernmark/Strommast - Relay.prefab")]
    public GameObject fernmarkRelay;
    [Tooltip("Empty = Assets/Prefabs/Postibule Sanctuary/Rela - Relay Pylon.prefab")]
    public GameObject postibuleRelay;

    [Header("Watchtower (Vakttorn / Wachturm / Strazarnica)")]
    [Tooltip("First military building: radar and a light laser that shoots pirates in range")]
    public ResourceCost watchtowerCost = new ResourceCost { iron = 60, copper = 30, silicate = 20 };
    public float watchtowerBuildTime = 14f;
    public float watchtowerRadius = 5f;
    public float watchtowerHealth = 350f;
    [Tooltip("Power it needs from a grid in range (Fernmark and Postibule; Grix towers have their own generators)")]
    public float watchtowerPowerDraw = 25f;
    [Tooltip("Laser reach")]
    public float watchtowerRange = 70f;
    [Tooltip("Seconds between shots")]
    public float watchtowerFireInterval = 2.2f;
    [Tooltip("Damage per beam (it hits instantly)")]
    public float watchtowerDamage = 45f;
    [Tooltip("Used by every faction until each has its own model. Empty = Assets/Prefabs/Placeholders/Watchtower.prefab " +
             "(Tools > Spacey > Build Placeholder Watchtower makes it)")]
    public GameObject watchtowerPrefab;
    [Tooltip("Empty = Assets/Prefabs/Fernmark/Wachturm - Watchtower.prefab")]
    public GameObject fernmarkWatchtower;
    [Tooltip("Empty = Assets/Prefabs/Postibule Sanctuary/Vakttorn - Watchtower.prefab")]
    public GameObject postibuleWatchtower;
    [Tooltip("Empty = Assets/Prefabs/Grix/Strazarnica - Watchtower.prefab")]
    public GameObject grixWatchtower;

    [Header("Power tech")]
    [Tooltip("Multiplies generator and relay ranges. 1 = no upgrades; the tech tree will raise it")]
    [Min(0.1f)] public float powerRangeMultiplier = 1f;
    [Tooltip("Power one finished generator supplies to its grid (a Vakttorn draws 25)")]
    public float generatorOutput = 100f;
    [Tooltip("Multiplies generator output. 1 = no upgrades; Kraftverk / Kraftwerk upgrades will raise it")]
    [Min(0.1f)] public float powerOutputMultiplier = 1f;

    [Header("Worker bot")]
    public ResourceCost workerBotCost = new ResourceCost { iron = 8, copper = 2 };
    [Tooltip("Seconds per mining bot (Free Build makes it 0.5)")]
    public float workerBotTrainTime = 7f;
    [Tooltip("Size of mining bots: scales the model and its click and hit radius")]
    [Min(0.1f)] public float botScale = 1f;
    [Tooltip("Used when a faction has no mining bot of its own. Empty = Assets/Prefabs/Worker Bot.prefab")]
    public GameObject workerBotPrefab;
    [Tooltip("Empty = Assets/Prefabs/Grix/Rudar - Mining Bot.prefab")]
    public GameObject grixWorkerBot;
    [Tooltip("Empty = use the default mining bot")]
    [UnityEngine.Serialization.FormerlySerializedAs("fairwayWorkerBot")] public GameObject fernmarkWorkerBot;
    [Tooltip("Empty = Assets/Prefabs/Postibule Sanctuary/Gravare - Mining Bot.prefab")]
    public GameObject postibuleWorkerBot;
    public float botSpeed = 14f;
    public float botTurnSpeedDegrees = 240f;
    public float botCargoCapacity = 10f;
    public float botCollectorRadius = 8f;
    public float botMiningStandOff = 5f;
    [Tooltip("Loose ore within this distance of the asteroid a bot is working on gets collected, even after the asteroid breaks up")]
    public float botGatherRadius = 30f;
    public float botFireInterval = 0.6f;
    public float botProjectileSpeed = 45f;
    public float botSelectRadius = 2.5f;
    public float botHealth = 40f;

    [Header("Gatherer bot")]
    [Tooltip("Follows the miners around its post; they unload into it, and it hauls the ore home when full")]
    public ResourceCost gathererCost = new ResourceCost { iron = 20, copper = 8 };
    public float gathererTrainTime = 10f;
    [Tooltip("Ore it carries before flying home (a miner carries Bot Cargo Capacity)")]
    public float gathererCapacity = 60f;
    [Tooltip("Miners this close hand their ore to it, and it follows miners this close to its post")]
    public float gathererReach = 90f;
    [Tooltip("Times the bot speed")]
    [Range(0.2f, 1.5f)] public float gathererSpeedFactor = 0.8f;
    [Tooltip("Used when a faction has no gatherer of its own. Empty = Assets/Prefabs/Grix/Prijevoznik - Transport.prefab")]
    public GameObject gathererPrefab;
    [Tooltip("Empty = Assets/Prefabs/Grix/Prijevoznik - Transport.prefab")]
    public GameObject grixGatherer;
    [Tooltip("Empty = Assets/Prefabs/Fernmark/Sammler - Gatherer.prefab")]
    public GameObject fernmarkGatherer;
    [Tooltip("Empty = Assets/Prefabs/Postibule Sanctuary/Barare - Gatherer.prefab")]
    public GameObject postibuleGatherer;
}

class BuildCatalog_Baker : Baker<BuildCatalog_Authoring>
{
    public override void Bake(BuildCatalog_Authoring a)
    {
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
            relayCost = a.relayCost,
            relayBuildTime = math.max(0.1f, a.relayBuildTime),
            relayRadius = math.max(1f, a.relayRadius),
            relayHealth = math.max(1f, a.relayHealth),
            relayRange = math.max(1f, a.relayRange),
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
        AddBuilding(buildings, BuildingId.Relay, CombatFaction.Fernmark, a.fernmarkRelay, "Assets/Prefabs/Fernmark/Strommast - Relay.prefab");
        AddBuilding(buildings, BuildingId.Watchtower, CombatFaction.Fernmark, a.fernmarkWatchtower, "Assets/Prefabs/Fernmark/Wachturm - Watchtower.prefab");
        AddBuilding(buildings, BuildingId.Watchtower, CombatFaction.PostibuleSanctuary, a.postibuleWatchtower, "Assets/Prefabs/Postibule Sanctuary/Vakttorn - Watchtower.prefab");
        AddBuilding(buildings, BuildingId.Watchtower, CombatFaction.Grix, a.grixWatchtower, "Assets/Prefabs/Grix/Strazarnica - Watchtower.prefab");
        AddBuilding(buildings, BuildingId.Relay, CombatFaction.PostibuleSanctuary, a.postibuleRelay, "Assets/Prefabs/Postibule Sanctuary/Rela - Relay Pylon.prefab");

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
