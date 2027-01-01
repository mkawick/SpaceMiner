using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

public enum BuildingId : byte
{
    WorkerFactory = 0,
    Storage = 1,
    Refinery = 2,
    Generator = 3,  // power plant (Fernmark and Postibule only; Grix ships have their own generators)
    PowerPole = 4,      // carries power on from a generator or another power pole
    Watchtower = 5, // first military building: radar + a light laser; needs power (Fernmark, Postibule)
}

public enum UnitId : byte
{
    WorkerBot = 0,   // mining bot
    BuilderBot = 1,  // planned
    DefenderBot = 2, // planned
    AttackerBot = 3, // planned
    DefenceShip = 4, // planned
    AttackShip = 5,  // planned
    Gatherer = 6,    // follows a group of miners, takes their ore, hauls it home when full
}

// An amount of each ResourceType, in enum order.
[System.Serializable]
public struct ResourceCost
{
    public float iron, copper, silicate, ice, carbon, gold, fermite;

    // Every amount times m, rounded to whole units.
    public ResourceCost Scaled(float m) => new ResourceCost
    {
        iron = math.round(iron * m), copper = math.round(copper * m), silicate = math.round(silicate * m),
        ice = math.round(ice * m), carbon = math.round(carbon * m), gold = math.round(gold * m), fermite = math.round(fermite * m)
    };

    public float Get(int type)
    {
        switch (type)
        {
            case 0: return iron;
            case 1: return copper;
            case 2: return silicate;
            case 3: return ice;
            case 4: return carbon;
            case 5: return gold;
            default: return fermite;
        }
    }

    // Every amount times m, not rounded (for costs paid a little at a time, like repairs).
    public ResourceCost Times(float m) => new ResourceCost
    {
        iron = iron * m, copper = copper * m, silicate = silicate * m, ice = ice * m, carbon = carbon * m, gold = gold * m, fermite = fermite * m
    };

    public bool IsFree => iron <= 0f && copper <= 0f && silicate <= 0f && ice <= 0f && carbon <= 0f && gold <= 0f && fermite <= 0f;

    public bool CanAfford(DynamicBuffer<CargoItem> cargo)
    {
        for (int i = 0; i < AsteroidFieldRules.ResourceCount; i++)
            if (Get(i) > 0f && (i >= cargo.Length || cargo[i].amount + 0.001f < Get(i)))
                return false;
        return true;
    }

    public void Pay(DynamicBuffer<CargoItem> cargo)
    {
        for (int i = 0; i < cargo.Length && i < AsteroidFieldRules.ResourceCount; i++)
        {
            CargoItem item = cargo[i];
            item.amount = math.max(0f, item.amount - Get(i));
            cargo[i] = item;
        }
    }
}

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

public static class PowerRules
{
    // Grix ships carry their own generators; the other two factions build a power grid.
    public static bool UsesPower(CombatFaction faction) =>
        faction == CombatFaction.Fernmark || faction == CombatFaction.PostibuleSanctuary;

    public static bool IsPowerBuilding(BuildingId id) => id == BuildingId.Generator || id == BuildingId.PowerPole;
}

// On generators and power poles. PowerNetworkSystem keeps range (catalog x tech multiplier) and connected up to date.
public struct PowerNode : IComponentData
{
    public float range;
    public bool connected; // a finished generator, or a finished power pole linked to one
    public Entity source;  // what powers this power pole (a generator or another power pole); Null for generators
    public float gridSupply; // power all generators on this node's grid supply
    public float gridDemand; // power the buildings on this grid ask for
}

// Where power arcs attach on a generator or power pole, in the building's own space (from the model's LinkPoint).
public struct PowerAnchor : IComponentData
{
    public float3 offset;
}

// On every building of a power-using faction: is it inside a connected generator's or power pole's range?
// Buildings that need power (military, radar, manufacturing) will check this.
public struct Powered : IComponentData
{
    public bool value;       // inside a connected grid's range, and (if it draws power) the grid had enough left for it
    public float draw;       // what it needs (0 = works without power)
    public float gridSupply; // its grid's total supply and demand, for the building panel
    public float gridDemand;
}

// A defensive turret on a building (the Watchtower): shoots the nearest pirate in range while the
// building is finished and, for power-using factions, powered.
public struct Turret : IComponentData
{
    public float range;
    public float interval;
    public float timer;
    public float damage;
    public float3 muzzle;      // where the beam leaves the tower, in the building's own space
}

// Where a turret building's shot leaves it, baked from the model's FiringPoint (TurretMount_Authoring).
public struct TurretMount : IComponentData
{
    public float3 muzzle;
}

// One shot of a turret's beam, drawn by TurretBeams for a moment (TurretSystem ages and removes it).
public struct TurretBeam : IComponentData
{
    public float3 from;
    public float3 to;
    public CombatFaction faction;
    public float age;
    public float life;
}

// A power pole's status lamp: two parts in the same place (Lamp_On / Lamp_Off in the model); one is shown.
public struct PowerLamp : IComponentData
{
    public Entity on;
    public Entity off;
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

// A gatherer bot (it also has a WorkerBot, so it can be selected and ordered like a miner).
// Serving: it stays near the miners around its post, and they unload into it. Hauling: full (or under fire),
// it flies to the nearest drop-off, unloads, and goes back. Right-click an asteroid or a spot to move its post.
// ---------------------------------------------------------------- Repair
// How a faction mends damaged buildings (each starts a while after the last hit):
//   Regrow        Grix: slow and free; the hive heals itself
//   Crew          Fernmark: fast, but the repair crew uses resources as it works
//   PowerRestore  Postibule: draws extra grid power while it runs; no spare power = no repair
public enum RepairMethod : byte
{
    Regrow = 0,
    Crew = 1,
    PowerRestore = 2,
}

// One faction's repair rule, baked from the Build Catalog's Repair list onto the catalog entity.
[InternalBufferCapacity(3)]
public struct RepairRule : IBufferElementData
{
    public CombatFaction faction;
    public RepairMethod method;
    public float rate;              // health per second, before upgrades and boosts
    public float perLevel;          // each repair upgrade level adds this fraction of the rate
    public float delay;             // seconds after the last hit before repair starts
    public ResourceCost costPer100; // Crew: paid as it goes, per 100 health mended
    public float powerDraw;         // PowerRestore: extra power drawn from the grid while repairing
}

// Each faction's repair upgrades so far (from the tech tree) and repair boosts bought (each +10%).
// Runtime state on the catalog entity; GameEcs.BuyRepairBoost adds a boost.
[InternalBufferCapacity(3)]
public struct RepairProgress : IBufferElementData
{
    public CombatFaction faction;
    public int level;
    public int boosts;
}

public static class RepairRules
{
    public const float BoostStep = 0.10f; // one bought repair boost = +10% repair rate

    public static float Rate(in RepairRule rule, in RepairProgress progress) =>
        rule.rate * (1f + rule.perLevel * progress.level) * (1f + BoostStep * progress.boosts);
}

public enum RepairState : byte
{
    Healthy = 0,     // full health (or the faction doesn't repair)
    Waiting = 1,     // hit recently; repair starts after the faction's delay
    Repairing = 2,
    NoResources = 3, // Crew: can't pay for the next bit
    NoPower = 4,     // PowerRestore: the grid has no spare power
}

// Added to every building by RepairSystem.
public struct Repair : IComponentData
{
    public RepairState state;
    public float lastHealth;  // to notice hits
    public float sinceHit;    // seconds since the last hit
    public float waitLeft;    // Waiting: seconds until repair starts
    public float rate;        // health per second right now (upgrades and boosts included)
    public float wantsPower;  // PowerRestore: power asked of the grid this frame
    public bool powerGranted; // set by PowerNetworkSystem: the grid had that much spare
}

// Where smoke or vapour leaves a building (a refinery's stacks), in the building's own space.
// RefinerySmoke draws it while the building is finished and powered.
[InternalBufferCapacity(6)]
public struct SmokeVent : IBufferElementData
{
    public float3 local;
}

// Cargo-hold indicator lights (the Bärare's storage cells), front to back. CargoLightSystem shows "on" for the
// first N lights and "off" for the rest, N rising with how full the hold is.
[InternalBufferCapacity(8)]
public struct CargoLight : IBufferElementData
{
    public Entity on, off;
}

public struct CargoLightsShown : IComponentData
{
    public int lit; // how many are on right now; -1 = not set up yet
}

public struct Gatherer : IComponentData
{
    public bool hauling;
    public float3 post;
    public bool hasPost;
    public bool ordered;   // the player picked this spot: keep it until miners have worked near it
    public float capacity;
}

// A unit prefab per faction (e.g. the Grix Rudar). Factions without one use WorkerBotPrefab.
[InternalBufferCapacity(4)]
public struct FactionUnitPrefab : IBufferElementData
{
    public UnitId unit;
    public CombatFaction faction;
    public Entity prefab;
}

// The player asks for a building here; BuildingSystem validates and places it.
public struct BuildRequest : IComponentData
{
    public BuildingId id;
    public float3 position;
    public quaternion rotation;
}

// The player asks a factory for one more bot.
// Add a unit to a factory's queue (free; it's paid for when it starts building).
public struct TrainRequest : IComponentData
{
    public Entity building;
    public UnitId unit;
}

// Take a waiting unit out of a factory's queue. index 0, the one being built, can't be removed.
public struct QueueRemoveRequest : IComponentData
{
    public Entity building;
    public int index;
}

// A factory's build queue, in order. Element 0 is the unit being built.
public struct QueuedUnit : IBufferElementData
{
    public UnitId unit;
}

public struct Building : IComponentData
{
    public BuildingId id;
    public CombatFaction faction;
    public float radius;
    public float buildTime;
    public float progress;  // seconds built so far; done when progress >= buildTime
    public float baseScale;

    public bool IsComplete => progress >= buildTime;
}

// Progress of a factory's queue. The front unit is paid for when it starts; if the player can't
// afford it, the queue stalls until they can.
public struct TrainQueue : IComponentData
{
    public float progress; // seconds into the current unit
    public bool paid;      // the current unit has been paid for
    public bool stalled;   // waiting for resources (or switched off in Bot Config)
    public int trained;
}

// What each unit costs and how long it takes. Mining bots read the Build Catalog; the others are
// placeholders until those units exist.
public static class UnitRules
{
    public const int MaxQueue = 10;

    // What the bot factory offers, in menu order.
    public static readonly UnitId[] FactoryUnits = { UnitId.WorkerBot, UnitId.Gatherer, UnitId.BuilderBot, UnitId.DefenderBot, UnitId.AttackerBot };

    public static bool Implemented(UnitId unit) => unit == UnitId.WorkerBot || unit == UnitId.Gatherer;

    public static ResourceCost PlannedCost(UnitId unit)
    {
        switch (unit)
        {
            case UnitId.BuilderBot: return new ResourceCost { iron = 25, copper = 10, silicate = 10 };
            case UnitId.DefenderBot: return new ResourceCost { iron = 40, copper = 15, carbon = 10 };
            case UnitId.AttackerBot: return new ResourceCost { iron = 50, copper = 20, carbon = 15, gold = 5 };
            case UnitId.DefenceShip: return new ResourceCost { iron = 150, copper = 60, carbon = 40, gold = 10 };
            case UnitId.AttackShip: return new ResourceCost { iron = 200, copper = 80, carbon = 60, gold = 20 };
            default: return new ResourceCost { iron = 8, copper = 2 };
        }
    }

    public static float PlannedTime(UnitId unit)
    {
        switch (unit)
        {
            case UnitId.BuilderBot: return 12f;
            case UnitId.DefenderBot: return 15f;
            case UnitId.AttackerBot: return 18f;
            case UnitId.DefenceShip: return 40f;
            case UnitId.AttackShip: return 50f;
            default: return 7f;
        }
    }
}

// Anything the player can click on. kind: 0 = unit, 1 = building.
public struct Selectable : IComponentData
{
    public float radius;
    public byte kind;
}

public enum BotState : byte
{
    Idle = 0,
    Moving = 1,
    Mining = 2,
    Returning = 3,
}

public struct WorkerBot : IComponentData
{
    public BotState state;
    public Entity home;        // the factory it delivers to
    public Entity target;      // asteroid being mined
    public float3 workSite;    // where that asteroid is (or was, once it breaks up)
    public bool hasWorkSite;
    public float3 destination; // for Moving
    public float fireTimer;
    public int number;         // shown in the worker list
    public float lastHealth;   // to notice being shot
}
