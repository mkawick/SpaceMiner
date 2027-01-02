using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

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

// A power pole's status lamp: two parts in the same place (Lamp_On / Lamp_Off in the model); one is shown.
public struct PowerLamp : IComponentData
{
    public Entity on;
    public Entity off;
}
