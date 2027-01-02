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
    [UnityEngine.Serialization.FormerlySerializedAs("relayCost")] public float powerPoleCost = 1f;
    [UnityEngine.Serialization.FormerlySerializedAs("relayBuildTime")] public float powerPoleBuildTime = 1f;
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
        generatorCost = Clamp(generatorCost), powerPoleCost = Clamp(powerPoleCost), powerPoleBuildTime = Clamp(powerPoleBuildTime),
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

// The Build Catalog: costs, build times, faction tuning, repair rules and each faction's building and bot
// prefabs. An asset (Assets/Settings/BuildCatalog.asset), edited in Tools > Spacey > Game Setup; the
// subscene's GameSetup_Authoring bakes it, and re-bakes whenever it changes.
[CreateAssetMenu(menuName = "Spacey/Build Catalog", fileName = "BuildCatalog")]
public class BuildCatalogSettings : ScriptableObject
{
    public const string DefaultPath = "Assets/Settings/BuildCatalog.asset";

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
            buildTime = 1.1f, storageCost = 0.9f, generatorCost = 0.9f, powerPoleCost = 0.8f, powerPoleBuildTime = 0.75f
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
    [Tooltip("Used when a faction has no prefab of its own. Empty = Assets/Prefabs/Placeholders/Worker Factory.prefab")]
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
    [Tooltip("Empty = Assets/Prefabs/Placeholders/Storage Depot.prefab")]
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
    [Tooltip("Powers power poles and buildings within Generator Range")]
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

    [Header("Power Pole (Fernmark and Postibule only)")]
    [UnityEngine.Serialization.FormerlySerializedAs("relayCost")] [Tooltip("Passes power on when a generator or another connected power pole is in range")]
    public ResourceCost powerPoleCost = new ResourceCost { iron = 30, copper = 20 };
    [UnityEngine.Serialization.FormerlySerializedAs("relayBuildTime")] public float powerPoleBuildTime = 8f;
    [UnityEngine.Serialization.FormerlySerializedAs("relayRadius")] public float powerPoleRadius = 4f;
    [UnityEngine.Serialization.FormerlySerializedAs("relayHealth")] public float powerPoleHealth = 150f;
    [UnityEngine.Serialization.FormerlySerializedAs("relayRange")] [Tooltip("How far a power pole sends power (before tech upgrades)")]
    public float powerPoleRange = 40f;
    [UnityEngine.Serialization.FormerlySerializedAs("fernmarkRelay")] [Tooltip("Empty = Assets/Prefabs/Fernmark/Strommast - Relay.prefab")]
    public GameObject fernmarkPowerPole;
    [UnityEngine.Serialization.FormerlySerializedAs("postibuleRelay")] [Tooltip("Empty = Assets/Prefabs/Postibule Sanctuary/Rela - Relay Pylon.prefab")]
    public GameObject postibulePowerPole;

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
    [Tooltip("Multiplies generator and power pole ranges. 1 = no upgrades; the tech tree will raise it")]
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
    [Tooltip("Used when a faction has no mining bot of its own. Empty = Assets/Prefabs/Placeholders/Worker Bot.prefab")]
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

    // ---------------------------------------------------------------- building prefabs
    // One building prefab slot: which building, for which faction (None = every faction without its own),
    // the prefab set here, and the path used when the slot is empty.
    public struct BuildingPrefabEntry
    {
        public BuildingId id;
        public CombatFaction faction;
        public GameObject assigned;
        public string fallbackPath;

        public BuildingPrefabEntry(BuildingId id, CombatFaction faction, GameObject assigned, string fallbackPath)
        {
            this.id = id;
            this.faction = faction;
            this.assigned = assigned;
            this.fallbackPath = fallbackPath;
        }
    }

    // Every building prefab slot. The subscene bakes these; the build menu shows them as placement ghosts.
    // Power buildings have no shared (faction None) slot, so factions without their own (the Grix) can't build them.
    public BuildingPrefabEntry[] BuildingPrefabs() => new[]
    {
            new BuildingPrefabEntry(BuildingId.WorkerFactory, CombatFaction.None, workerFactoryPrefab, "Assets/Prefabs/Placeholders/Worker Factory.prefab"),
            new BuildingPrefabEntry(BuildingId.WorkerFactory, CombatFaction.Grix, grixWorkerFactory, "Assets/Prefabs/Grix/Tvornica - Worker Factory.prefab"),
            new BuildingPrefabEntry(BuildingId.WorkerFactory, CombatFaction.Fernmark, fernmarkWorkerFactory, "Assets/Prefabs/Fernmark/Roboterstube - Worker Factory.prefab"),
            new BuildingPrefabEntry(BuildingId.WorkerFactory, CombatFaction.PostibuleSanctuary, postibuleWorkerFactory, "Assets/Prefabs/Postibule Sanctuary/Robotkammare - Worker Factory.prefab"),
            new BuildingPrefabEntry(BuildingId.Storage, CombatFaction.None, storagePrefab, "Assets/Prefabs/Placeholders/Storage Depot.prefab"),
            new BuildingPrefabEntry(BuildingId.Storage, CombatFaction.Grix, grixStorage, "Assets/Prefabs/Grix/Skladiste - Storage Depot.prefab"),
            new BuildingPrefabEntry(BuildingId.Refinery, CombatFaction.None, refineryPrefab, "Assets/Prefabs/Grix/Rafinerija - Refinery.prefab"),
            new BuildingPrefabEntry(BuildingId.Refinery, CombatFaction.Grix, grixRefinery, "Assets/Prefabs/Grix/Rafinerija - Refinery.prefab"),
            new BuildingPrefabEntry(BuildingId.Storage, CombatFaction.Fernmark, fernmarkStorage, "Assets/Prefabs/Fernmark/Lager - Storage Depot.prefab"),
            new BuildingPrefabEntry(BuildingId.Refinery, CombatFaction.Fernmark, fernmarkRefinery, "Assets/Prefabs/Fernmark/Raffinerie - Refinery.prefab"),
            new BuildingPrefabEntry(BuildingId.Storage, CombatFaction.PostibuleSanctuary, postibuleStorage, "Assets/Prefabs/Postibule Sanctuary/Forrad - Storage Depot.prefab"),
            new BuildingPrefabEntry(BuildingId.Refinery, CombatFaction.PostibuleSanctuary, postibuleRefinery, "Assets/Prefabs/Postibule Sanctuary/Raffinaderi - Refinery.prefab"),
            new BuildingPrefabEntry(BuildingId.Watchtower, CombatFaction.None, watchtowerPrefab, "Assets/Prefabs/Placeholders/Watchtower.prefab"),
            new BuildingPrefabEntry(BuildingId.Generator, CombatFaction.Fernmark, fernmarkGenerator, "Assets/Prefabs/Fernmark/Kraftwerk - Power Generator.prefab"),
            new BuildingPrefabEntry(BuildingId.Generator, CombatFaction.PostibuleSanctuary, postibuleGenerator, "Assets/Prefabs/Postibule Sanctuary/Kraftverk - Power Generator.prefab"),
            new BuildingPrefabEntry(BuildingId.PowerPole, CombatFaction.Fernmark, fernmarkPowerPole, "Assets/Prefabs/Fernmark/Strommast - Relay.prefab"),
            new BuildingPrefabEntry(BuildingId.Watchtower, CombatFaction.Fernmark, fernmarkWatchtower, "Assets/Prefabs/Fernmark/Wachturm - Watchtower.prefab"),
            new BuildingPrefabEntry(BuildingId.Watchtower, CombatFaction.PostibuleSanctuary, postibuleWatchtower, "Assets/Prefabs/Postibule Sanctuary/Vakttorn - Watchtower.prefab"),
            new BuildingPrefabEntry(BuildingId.Watchtower, CombatFaction.Grix, grixWatchtower, "Assets/Prefabs/Grix/Strazarnica - Watchtower.prefab"),
            new BuildingPrefabEntry(BuildingId.PowerPole, CombatFaction.PostibuleSanctuary, postibulePowerPole, "Assets/Prefabs/Postibule Sanctuary/Rela - Relay Pylon.prefab")
    };

    // The prefab a faction builds for this building (its own, else the shared one), as the game picks it.
    public GameObject BuildingPrefab(BuildingId id, CombatFaction faction)
    {
        GameObject fallback = null;
        foreach (BuildingPrefabEntry e in BuildingPrefabs())
        {
            if (e.id != id)
                continue;
            GameObject prefab = e.assigned;
#if UNITY_EDITOR
            if (prefab == null && !string.IsNullOrEmpty(e.fallbackPath))
                prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(e.fallbackPath);
#endif
            if (prefab == null)
                continue;
            if (e.faction == faction)
                return prefab;
            if (e.faction == CombatFaction.None)
                fallback = prefab;
        }
        return fallback;
    }
}
