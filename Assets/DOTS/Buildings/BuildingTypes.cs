using Unity.Entities;
using Unity.Mathematics;

public enum BuildingId : byte
{
    WorkerFactory = 0,
    Storage = 1,
    Refinery = 2,
    Generator = 3,  // power plant (Fernmark and Postibule only; Grix ships have their own generators)
    Relay = 4,      // carries power on from a generator or another relay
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

// Global build settings, baked from BuildCatalog_Authoring.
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

    // Power (Fernmark and Postibule). A generator powers relays and buildings within generatorRange;
    // a connected relay passes power on within relayRange. powerRangeMultiplier is for tech-tree upgrades.
    public ResourceCost generatorCost;
    public float generatorBuildTime;
    public float generatorRadius;
    public float generatorHealth;
    public float generatorRange;

    public ResourceCost relayCost;
    public float relayBuildTime;
    public float relayRadius;
    public float relayHealth;
    public float relayRange;

    public float powerRangeMultiplier;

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
            case BuildingId.Relay: return relayCost;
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
            case BuildingId.Relay: return relayRadius;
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
            case BuildingId.Relay: return relayBuildTime;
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
            case BuildingId.Relay: return relayHealth;
            default: return workerFactoryHealth;
        }
    }

    // How far a generator or relay sends power, after tech upgrades. 0 for other buildings.
    public float PowerRangeOf(BuildingId id)
    {
        float m = powerRangeMultiplier > 0f ? powerRangeMultiplier : 1f;
        return id == BuildingId.Generator ? generatorRange * m : id == BuildingId.Relay ? relayRange * m : 0f;
    }
}

public static class PowerRules
{
    // Grix ships carry their own generators; the other two factions build a power grid.
    public static bool UsesPower(CombatFaction faction) =>
        faction == CombatFaction.Fernmark || faction == CombatFaction.PostibuleSanctuary;

    public static bool IsPowerBuilding(BuildingId id) => id == BuildingId.Generator || id == BuildingId.Relay;
}

// On generators and relays. PowerNetworkSystem keeps range (catalog x tech multiplier) and connected up to date.
public struct PowerNode : IComponentData
{
    public float range;
    public bool connected; // a finished generator, or a finished relay linked to one
    public Entity source;  // what powers this relay (a generator or another relay); Null for generators
}

// Where power arcs attach on a generator or relay, in the building's own space (from the model's LinkPoint).
public struct PowerAnchor : IComponentData
{
    public float3 offset;
}

// On every building of a power-using faction: is it inside a connected generator's or relay's range?
// Buildings that need power (military, radar, manufacturing) will check this.
public struct Powered : IComponentData
{
    public bool value;
}

// A relay's status lamp: two parts in the same place (Lamp_On / Lamp_Off in the model); one is shown.
public struct PowerLamp : IComponentData
{
    public Entity on;
    public Entity off;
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
