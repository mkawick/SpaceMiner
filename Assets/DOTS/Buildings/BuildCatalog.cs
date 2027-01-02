using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

// Global build settings, baked from the Build Catalog asset (BuildCatalogSettings).
public struct BuildCatalog : IComponentData
{
    public float placementRange;    // how far from the player's ship buildings may go
    public bool freeBuild;          // testing: ignore costs and build instantly

    public ResourceCost workerFactoryCost;
    public float workerFactoryBuildTime;
    public float workerFactoryRadius;
    public float workerFactoryHealth;

    public ResourceCost storageCost;
    public float storageBuildTime;
    public float storageRadius;
    public float storageHealth;

    public ResourceCost refineryCost;
    public float refineryBuildTime;
    public float refineryRadius;
    public float refineryHealth;

    // Power (Fernmark and Postibule). A generator powers power poles and buildings within generatorRange;
    // a connected power pole passes power on within powerPoleRange. powerRangeMultiplier is for tech-tree upgrades.
    public ResourceCost generatorCost;
    public float generatorBuildTime;
    public float generatorRadius;
    public float generatorHealth;
    public float generatorRange;

    public ResourceCost powerPoleCost;
    public float powerPoleBuildTime;
    public float powerPoleRadius;
    public float powerPoleHealth;
    public float powerPoleRange;

    public float powerRangeMultiplier;
    public ResourceCost watchtowerCost;
    public float watchtowerBuildTime;
    public float watchtowerRadius;
    public float watchtowerHealth;
    public float watchtowerPowerDraw;   // Grix towers draw nothing (their own generators)
    public float watchtowerRange;       // laser reach
    public float watchtowerFireInterval;
    public float watchtowerDamage;

    public float generatorOutput;        // power one finished generator supplies to its grid
    public float powerOutputMultiplier;  // tech-tree upgrades to generator output (Kraftverk / Kraftwerk stages)

    public ResourceCost workerBotCost;
    public float workerBotTrainTime;
    public float botSpeed;
    public float botTurnSpeed;      // radians per second
    public float botCargoCapacity;
    public float botCollectorRadius;
    public float botMiningStandOff; // distance kept from the asteroid's surface while mining
    public float botGatherRadius;   // loose ore this close to the work site gets picked up
    public float botFireInterval;
    public float botProjectileSpeed;
    public float botSelectRadius;
    public float botHealth;
    public float botScale;             // size multiplier for mining bots (model, click and hit radius)
    public ResourceCost startingResources; // what the player starts with

    public ResourceCost gathererCost;
    public float gathererTrainTime;
    public float gathererCapacity;     // how much ore it carries before flying home
    public float gathererReach;        // miners this close hand their ore to it; it follows miners this close to its post
    public float gathererSpeedFactor;  // times bot speed (loaded haulers are slower)

    // The same numbers after a faction's tuning (see FactionTuning).
    public ResourceCost CostOf(BuildingId id, in FactionTuning t) => CostOf(id).Scaled(t.BuildingCostMul(id));
    public float BuildTimeOf(BuildingId id, in FactionTuning t) => BuildTimeOf(id) * t.BuildTimeMul(id);
    public float HealthOf(BuildingId id, in FactionTuning t) => HealthOf(id) * t.buildingHealth;
    public ResourceCost UnitCost(UnitId unit, in FactionTuning t) => UnitCost(unit).Scaled(t.UnitCostMul(unit));
    public float UnitTime(UnitId unit, in FactionTuning t) => freeBuild ? 0.5f : UnitTime(unit) * t.UnitTimeMul(unit);

    public ResourceCost UnitCost(UnitId unit) =>
        unit == UnitId.WorkerBot ? workerBotCost : unit == UnitId.Gatherer ? gathererCost : UnitRules.PlannedCost(unit);
    public float UnitTime(UnitId unit) => freeBuild ? 0.5f
        : unit == UnitId.WorkerBot ? workerBotTrainTime : unit == UnitId.Gatherer ? gathererTrainTime : UnitRules.PlannedTime(unit);

    public ResourceCost CostOf(BuildingId id)
    {
        switch (id)
        {
            case BuildingId.Storage: return storageCost;
            case BuildingId.Refinery: return refineryCost;
            case BuildingId.Generator: return generatorCost;
            case BuildingId.PowerPole: return powerPoleCost;
            case BuildingId.Watchtower: return watchtowerCost;
            default: return workerFactoryCost;
        }
    }

    public float RadiusOf(BuildingId id)
    {
        switch (id)
        {
            case BuildingId.Storage: return storageRadius;
            case BuildingId.Refinery: return refineryRadius;
            case BuildingId.Generator: return generatorRadius;
            case BuildingId.PowerPole: return powerPoleRadius;
            case BuildingId.Watchtower: return watchtowerRadius;
            default: return workerFactoryRadius;
        }
    }

    public float BuildTimeOf(BuildingId id)
    {
        switch (id)
        {
            case BuildingId.Storage: return storageBuildTime;
            case BuildingId.Refinery: return refineryBuildTime;
            case BuildingId.Generator: return generatorBuildTime;
            case BuildingId.PowerPole: return powerPoleBuildTime;
            case BuildingId.Watchtower: return watchtowerBuildTime;
            default: return workerFactoryBuildTime;
        }
    }

    public float HealthOf(BuildingId id)
    {
        switch (id)
        {
            case BuildingId.Storage: return storageHealth;
            case BuildingId.Refinery: return refineryHealth;
            case BuildingId.Generator: return generatorHealth;
            case BuildingId.PowerPole: return powerPoleHealth;
            case BuildingId.Watchtower: return watchtowerHealth;
            default: return workerFactoryHealth;
        }
    }

    // Power a finished generator of this faction supplies, after tech upgrades and faction tuning.
    public float GeneratorOutput(in FactionTuning t) =>
        generatorOutput * (powerOutputMultiplier > 0f ? powerOutputMultiplier : 1f) * t.generatorOutput;

    // Power a building needs to work. 0 = works without power (everything today; the Vakttorn comes next).
    public float PowerDrawOf(BuildingId id) => id == BuildingId.Watchtower ? watchtowerPowerDraw : 0f;

    // How far a generator or power pole sends power, after tech upgrades. 0 for other buildings.
    public float PowerRangeOf(BuildingId id)
    {
        float m = powerRangeMultiplier > 0f ? powerRangeMultiplier : 1f;
        return id == BuildingId.Generator ? generatorRange * m : id == BuildingId.PowerPole ? powerPoleRange * m : 0f;
    }
}

// How one faction differs from the shared Build Catalog numbers: multipliers, 1 = the shared value.
// This is where each faction's power curve is tuned (see the Faction Strategy Synopsis). Baked from
// the Build Catalog asset's Faction Tuning list onto the catalog entity.
[InternalBufferCapacity(3)]
public struct FactionTuning : IBufferElementData
{
    public CombatFaction faction;

    // Mining bots
    public float minerFireInterval; // > 1 = mines more slowly
    public float minerCargo;
    public float minerTrainTime;
    public float minerCost;
    public float minerHealth;

    // Gatherers
    public float gathererCapacity;
    public float gathererTrainTime;
    public float gathererCost;

    // Buildings: all of them, then per building on top
    public float buildTime;
    public float buildingCost;
    public float buildingHealth;
    public float factoryCost;
    public float storageCost;
    public float refineryCost;
    public float generatorCost;
    public float powerPoleCost;
    public float powerPoleBuildTime;
    public float generatorOutput;

    public static FactionTuning Neutral => new FactionTuning
    {
        faction = CombatFaction.None,
        minerFireInterval = 1f, minerCargo = 1f, minerTrainTime = 1f, minerCost = 1f, minerHealth = 1f,
        gathererCapacity = 1f, gathererTrainTime = 1f, gathererCost = 1f,
        buildTime = 1f, buildingCost = 1f, buildingHealth = 1f,
        factoryCost = 1f, storageCost = 1f, refineryCost = 1f, generatorCost = 1f, powerPoleCost = 1f, powerPoleBuildTime = 1f,
        generatorOutput = 1f
    };

    public float BuildingCostMul(BuildingId id)
    {
        float m = id == BuildingId.WorkerFactory ? factoryCost : id == BuildingId.Storage ? storageCost
                : id == BuildingId.Refinery ? refineryCost : id == BuildingId.Generator ? generatorCost
                : id == BuildingId.PowerPole ? powerPoleCost : 1f;
        return buildingCost * m;
    }

    public float BuildTimeMul(BuildingId id) => buildTime * (id == BuildingId.PowerPole ? powerPoleBuildTime : 1f);
    public float UnitCostMul(UnitId unit) => unit == UnitId.WorkerBot ? minerCost : unit == UnitId.Gatherer ? gathererCost : 1f;
    public float UnitTimeMul(UnitId unit) => unit == UnitId.WorkerBot ? minerTrainTime : unit == UnitId.Gatherer ? gathererTrainTime : 1f;

    // The tuning for a faction, or Neutral when it has none.
    public static FactionTuning Find(NativeArray<FactionTuning> all, CombatFaction faction)
    {
        for (int i = 0; i < all.Length; i++)
            if (all[i].faction == faction)
                return all[i];
        return Neutral;
    }
}

// A building prefab per faction. faction None = the fallback used when a faction has no prefab.
[InternalBufferCapacity(4)]
public struct FactionBuildingPrefab : IBufferElementData
{
    public BuildingId id;
    public CombatFaction faction;
    public Entity prefab;
}

public struct WorkerBotPrefab : IComponentData
{
    public Entity prefab;   // used when a faction has no mining bot of its own
    public Entity gatherer; // used when a faction has no gatherer of its own (the Grix Prijevoznik for now)
}

// A unit prefab per faction (e.g. the Grix Rudar). Factions without one use WorkerBotPrefab.
[InternalBufferCapacity(4)]
public struct FactionUnitPrefab : IBufferElementData
{
    public UnitId unit;
    public CombatFaction faction;
    public Entity prefab;
}
