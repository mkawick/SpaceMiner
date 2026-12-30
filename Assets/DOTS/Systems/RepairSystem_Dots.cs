using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

// Repairs finished buildings, the way each faction does it (RepairRule, from the Build Catalog's Repair list):
// a while after its last hit, a damaged building heals at its faction's rate (times repair upgrades and
// bought boosts). Crew repairs (Fernmark) take resources from the player as they go and pause when they
// can't be paid; power repairs (Postibule) ask the grid for extra power and pause when there is none to spare
// (PowerNetworkSystem answers in Repair.powerGranted). Buildings of other players are repaired for free.
[UpdateBefore(typeof(PowerNetworkSystem_Dots))]
public partial struct RepairSystem_Dots : ISystem
{
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<BuildCatalog>();
    }

    public void OnUpdate(ref SystemState state)
    {
        EntityManager em = state.EntityManager;
        Entity catalogEntity = SystemAPI.GetSingletonEntity<BuildCatalog>();
        if (!em.HasBuffer<RepairRule>(catalogEntity))
            return;
        // New buildings get a Repair (structural, so before the main loop).
        EntityQuery fresh = SystemAPI.QueryBuilder().WithAll<Building, Health>().WithNone<Repair>().Build();
        if (!fresh.IsEmpty)
        {
            NativeArray<Entity> added = fresh.ToEntityArray(Allocator.Temp);
            foreach (Entity e in added)
                em.AddComponentData(e, new Repair { lastHealth = em.GetComponentData<Health>(e).current });
            added.Dispose();
        }

        NativeArray<RepairRule> rules = em.GetBuffer<RepairRule>(catalogEntity).ToNativeArray(Allocator.Temp);
        if (!em.HasBuffer<RepairProgress>(catalogEntity))
            em.AddBuffer<RepairProgress>(catalogEntity);
        NativeArray<RepairProgress> progress = em.GetBuffer<RepairProgress>(catalogEntity).ToNativeArray(Allocator.Temp);
        bool free = SystemAPI.GetSingleton<BuildCatalog>().freeBuild; // Free Build: repairs still run, but cost nothing

        CombatFaction playerFaction = SystemAPI.HasSingleton<AsteroidFieldConfig>()
            ? SystemAPI.GetSingleton<AsteroidFieldConfig>().playerFaction : CombatFaction.None;
        Entity player = Entity.Null;
        foreach (var (playerTransform, entity) in SystemAPI.Query<RefRO<LocalTransform>>().WithAll<InputData_Dots, CargoItem>().WithEntityAccess())
        {
            player = entity;
            break;
        }
        BufferLookup<CargoItem> cargoLookup = SystemAPI.GetBufferLookup<CargoItem>();
        float dt = SystemAPI.Time.DeltaTime;

        foreach (var (repair, health, building) in SystemAPI.Query<RefRW<Repair>, RefRW<Health>, RefRO<Building>>())
        {
            Repair r = repair.ValueRO;
            Health h = health.ValueRO;
            r.wantsPower = 0f;
            if (h.current < r.lastHealth - 0.01f)
                r.sinceHit = 0f;
            else
                r.sinceHit += dt;

            int ruleIndex = Find(rules, building.ValueRO.faction);
            float missing = h.max - h.current;
            if (!building.ValueRO.IsComplete || ruleIndex < 0 || missing <= 0.01f)
            {
                r.state = RepairState.Healthy;
                r.rate = 0f;
                r.lastHealth = h.current;
                repair.ValueRW = r;
                continue;
            }

            RepairRule rule = rules[ruleIndex];
            RepairProgress p = FindProgress(progress, rule.faction);
            r.rate = RepairRules.Rate(rule, p);
            if (r.sinceHit < rule.delay)
            {
                r.state = RepairState.Waiting;
                r.waitLeft = rule.delay - r.sinceHit;
                r.lastHealth = h.current;
                repair.ValueRW = r;
                continue;
            }
            r.waitLeft = 0f;

            float heal = math.min(r.rate * dt, missing);
            r.state = RepairState.Repairing;
            if (rule.method == RepairMethod.PowerRestore)
            {
                r.wantsPower = rule.powerDraw;
                if (rule.powerDraw > 0f && !r.powerGranted)
                {
                    r.state = RepairState.NoPower;
                    heal = 0f;
                }
            }
            else if (rule.method == RepairMethod.Crew && !free && !rule.costPer100.IsFree &&
                     building.ValueRO.faction == playerFaction && player != Entity.Null && cargoLookup.HasBuffer(player))
            {
                DynamicBuffer<CargoItem> cargo = cargoLookup[player];
                ResourceCost cost = rule.costPer100.Times(heal / 100f);
                if (cost.CanAfford(cargo))
                    cost.Pay(cargo);
                else
                {
                    r.state = RepairState.NoResources;
                    heal = 0f;
                }
            }

            h.current = math.min(h.max, h.current + heal);
            health.ValueRW = h;
            r.lastHealth = h.current;
            repair.ValueRW = r;
        }
        rules.Dispose();
        progress.Dispose();
    }

    private static int Find(NativeArray<RepairRule> rules, CombatFaction faction)
    {
        for (int i = 0; i < rules.Length; i++)
            if (rules[i].faction == faction)
                return i;
        return -1;
    }

    private static RepairProgress FindProgress(NativeArray<RepairProgress> all, CombatFaction faction)
    {
        for (int i = 0; i < all.Length; i++)
            if (all[i].faction == faction)
                return all[i];
        return new RepairProgress { faction = faction };
    }
}
