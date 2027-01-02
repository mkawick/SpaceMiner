using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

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
