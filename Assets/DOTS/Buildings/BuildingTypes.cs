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

// The player asks for a building here; BuildingSystem validates and places it.
public struct BuildRequest : IComponentData
{
    public BuildingId id;
    public float3 position;
    public quaternion rotation;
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

// Anything the player can click on. kind: 0 = unit, 1 = building.
public struct Selectable : IComponentData
{
    public float radius;
    public byte kind;
}
