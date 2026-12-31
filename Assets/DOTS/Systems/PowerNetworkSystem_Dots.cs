using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;
using Unity.Transforms;

// The power grid (Fernmark and Postibule). Every frame:
//   - each generator and power pole gets its range from the Build Catalog (times the tech multiplier)
//   - finished generators are connected; a finished power pole is connected if a connected generator or
//     power pole of the same faction has it in range (so power poles chain outwards from a generator)
//   - connected nodes that reach each other form one grid; its supply = its finished generators' output
//   - every building of a power-using faction is Powered if a connected generator or power pole reaches it and,
//     when it draws power, its grid still has enough left (first come, first served)
//   - power pole lamps show Lamp_On while connected, Lamp_Off otherwise
[UpdateAfter(typeof(BuildingSystem_Dots))]
public partial struct PowerNetworkSystem_Dots : ISystem
{
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<BuildCatalog>();
    }

    public void OnUpdate(ref SystemState state)
    {
        EntityManager em = state.EntityManager;
        BuildCatalog catalog = SystemAPI.GetSingleton<BuildCatalog>();

        EntityQuery nodeQuery = SystemAPI.QueryBuilder()
            .WithAll<PowerNode, Building, LocalTransform>().WithNone<DestroyedEntityTag_Dots>().Build();
        NativeArray<Entity> nodes = nodeQuery.ToEntityArray(Allocator.Temp);
        NativeArray<Building> nodeBuildings = nodeQuery.ToComponentDataArray<Building>(Allocator.Temp);
        NativeArray<LocalTransform> nodePlaces = nodeQuery.ToComponentDataArray<LocalTransform>(Allocator.Temp);
        int n = nodes.Length;
        var range = new NativeArray<float>(n, Allocator.Temp);
        var connected = new NativeArray<bool>(n, Allocator.Temp);
        var source = new NativeArray<Entity>(n, Allocator.Temp); // who fed each power pole, for the power arcs
        var open = new NativeList<int>(n, Allocator.Temp);

        // Generators start the network.
        for (int i = 0; i < n; i++)
        {
            range[i] = catalog.PowerRangeOf(nodeBuildings[i].id);
            if (nodeBuildings[i].id == BuildingId.Generator && nodeBuildings[i].IsComplete)
            {
                connected[i] = true;
                open.Add(i);
            }
        }
        // Spread outwards through finished power poles in range.
        while (open.Length > 0)
        {
            int i = open[open.Length - 1];
            open.RemoveAt(open.Length - 1);
            for (int j = 0; j < n; j++)
            {
                if (connected[j] || nodeBuildings[j].id != BuildingId.PowerPole || !nodeBuildings[j].IsComplete ||
                    nodeBuildings[j].faction != nodeBuildings[i].faction)
                    continue;
                if (math.distance(nodePlaces[i].Position.xz, nodePlaces[j].Position.xz) <= range[i])
                {
                    connected[j] = true;
                    source[j] = nodes[i];
                    open.Add(j);
                }
            }
        }

        // Grids: connected nodes of one faction that reach each other share one supply.
        var grid = new NativeArray<int>(n, Allocator.Temp);
        for (int i = 0; i < n; i++)
            grid[i] = i;
        for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
            {
                if (!connected[i] || !connected[j] || nodeBuildings[i].faction != nodeBuildings[j].faction)
                    continue;
                float d = math.distance(nodePlaces[i].Position.xz, nodePlaces[j].Position.xz);
                if (d <= range[i] || d <= range[j])
                    Union(grid, i, j);
            }

        NativeArray<FactionTuning> tunings = SystemAPI.TryGetSingletonBuffer<FactionTuning>(out DynamicBuffer<FactionTuning> tuningBuffer, true)
            ? tuningBuffer.ToNativeArray(Allocator.Temp)
            : new NativeArray<FactionTuning>(0, Allocator.Temp);
        var supply = new NativeArray<float>(n, Allocator.Temp);
        var demand = new NativeArray<float>(n, Allocator.Temp);
        var left = new NativeArray<float>(n, Allocator.Temp);
        for (int i = 0; i < n; i++)
            if (connected[i] && nodeBuildings[i].id == BuildingId.Generator)
                supply[Root(grid, i)] += catalog.GeneratorOutput(FactionTuning.Find(tunings, nodeBuildings[i].faction));
        for (int i = 0; i < n; i++)
            left[i] = supply[i];

        // Buildings: covered by a connected node, and served from that grid's supply in turn.
        ComponentLookup<Repair> repairs = SystemAPI.GetComponentLookup<Repair>();
        foreach (var (powered, building, transform, entity) in
                 SystemAPI.Query<RefRW<Powered>, RefRO<Building>, RefRO<LocalTransform>>().WithEntityAccess())
        {
            int g = -1;
            for (int i = 0; i < n && g < 0; i++)
                if (connected[i] && nodeBuildings[i].faction == building.ValueRO.faction &&
                    math.distance(nodePlaces[i].Position.xz, transform.ValueRO.Position.xz) <= range[i])
                    g = Root(grid, i);

            float draw = building.ValueRO.IsComplete ? catalog.PowerDrawOf(building.ValueRO.id) : 0f;
            bool on = g >= 0;
            if (on && draw > 0f)
            {
                demand[g] += draw;
                on = left[g] >= draw;
                if (on)
                    left[g] -= draw;
            }
            // Power repairs (Postibule) ask for extra power on top; without spare power the repair waits,
            // but the building itself stays on.
            if (repairs.HasComponent(entity))
            {
                Repair repair = repairs[entity];
                bool granted = false;
                if (on && g >= 0 && repair.wantsPower > 0f)
                {
                    demand[g] += repair.wantsPower;
                    granted = left[g] >= repair.wantsPower;
                    if (granted)
                        left[g] -= repair.wantsPower;
                }
                repair.powerGranted = granted;
                repairs[entity] = repair;
            }
            powered.ValueRW = new Powered
            {
                value = on,
                draw = draw,
                gridSupply = g >= 0 ? supply[g] : 0f,
                gridDemand = 0f // filled in below, once every building has been counted
            };
        }
        // Second pass: every building learns its grid's full demand.
        foreach (var (powered, building, transform) in
                 SystemAPI.Query<RefRW<Powered>, RefRO<Building>, RefRO<LocalTransform>>())
        {
            for (int i = 0; i < n; i++)
                if (connected[i] && nodeBuildings[i].faction == building.ValueRO.faction &&
                    math.distance(nodePlaces[i].Position.xz, transform.ValueRO.Position.xz) <= range[i])
                {
                    powered.ValueRW.gridDemand = demand[Root(grid, i)];
                    break;
                }
        }

        for (int i = 0; i < n; i++)
        {
            int g = Root(grid, i);
            em.SetComponentData(nodes[i], new PowerNode
            {
                range = range[i], connected = connected[i], source = source[i],
                gridSupply = connected[i] ? supply[g] : 0f,
                gridDemand = connected[i] ? demand[g] : 0f
            });
        }
        grid.Dispose();
        supply.Dispose();
        demand.Dispose();
        left.Dispose();
        tunings.Dispose();

        // Power pole lamps (structural changes, so after the queries).
        for (int i = 0; i < n; i++)
        {
            if (!em.HasComponent<PowerLamp>(nodes[i]))
                continue;
            PowerLamp lamp = em.GetComponentData<PowerLamp>(nodes[i]);
            Show(em, lamp.on, connected[i]);
            Show(em, lamp.off, !connected[i]);
        }

        // Other buildings with a status lamp (the Wachturm's searchlight): lit while finished and powered.
        EntityQuery lampQuery = SystemAPI.QueryBuilder().WithAll<PowerLamp, Building>().WithNone<PowerNode>().Build();
        NativeArray<Entity> lamped = lampQuery.ToEntityArray(Allocator.Temp);
        for (int i = 0; i < lamped.Length; i++)
        {
            bool lit = em.GetComponentData<Building>(lamped[i]).IsComplete &&
                       (!em.HasComponent<Powered>(lamped[i]) || em.GetComponentData<Powered>(lamped[i]).value);
            PowerLamp lamp = em.GetComponentData<PowerLamp>(lamped[i]);
            Show(em, lamp.on, lit);
            Show(em, lamp.off, !lit);
        }
        lamped.Dispose();

        nodes.Dispose();
        nodeBuildings.Dispose();
        nodePlaces.Dispose();
        range.Dispose();
        connected.Dispose();
        source.Dispose();
        open.Dispose();
    }

    private static int Root(NativeArray<int> grid, int i)
    {
        while (grid[i] != i)
        {
            grid[i] = grid[grid[i]];
            i = grid[i];
        }
        return i;
    }

    private static void Union(NativeArray<int> grid, int a, int b)
    {
        a = Root(grid, a);
        b = Root(grid, b);
        if (a != b)
            grid[b] = a;
    }

    private static void Show(EntityManager em, Entity part, bool visible)
    {
        if (part == Entity.Null || !em.Exists(part))
            return;
        bool hidden = em.HasComponent<DisableRendering>(part);
        if (visible && hidden)
            em.RemoveComponent<DisableRendering>(part);
        else if (!visible && !hidden)
            em.AddComponent<DisableRendering>(part);
    }
}
