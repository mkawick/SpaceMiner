using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

public struct Gatherer : IComponentData
{
    public bool hauling;
    public float3 post;
    public bool hasPost;
    public bool ordered;   // the player picked this spot: keep it until miners have worked near it
    public float capacity;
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
