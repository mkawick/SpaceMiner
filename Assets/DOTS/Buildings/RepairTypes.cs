using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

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
