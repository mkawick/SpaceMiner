using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;
using Unity.Transforms;

// The power grid (Fernmark and Postibule). Every frame:
//   - each generator and relay gets its range from the Build Catalog (times the tech multiplier)
//   - finished generators are connected; a finished relay is connected if a connected generator or
//     relay of the same faction has it in range (so relays chain outwards from a generator)
//   - every building of a power-using faction is Powered if a connected generator or relay reaches it
//   - relay lamps show Lamp_On while connected, Lamp_Off otherwise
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
        var source = new NativeArray<Entity>(n, Allocator.Temp); // who fed each relay, for the power arcs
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
        // Spread outwards through finished relays in range.
        while (open.Length > 0)
        {
            int i = open[open.Length - 1];
            open.RemoveAt(open.Length - 1);
            for (int j = 0; j < n; j++)
            {
                if (connected[j] || nodeBuildings[j].id != BuildingId.Relay || !nodeBuildings[j].IsComplete ||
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

        for (int i = 0; i < n; i++)
            em.SetComponentData(nodes[i], new PowerNode { range = range[i], connected = connected[i], source = source[i] });

        // Which buildings are inside a connected node's range.
        foreach (var (powered, building, transform) in
                 SystemAPI.Query<RefRW<Powered>, RefRO<Building>, RefRO<LocalTransform>>())
        {
            bool on = false;
            for (int i = 0; i < n && !on; i++)
                on = connected[i] && nodeBuildings[i].faction == building.ValueRO.faction &&
                     math.distance(nodePlaces[i].Position.xz, transform.ValueRO.Position.xz) <= range[i];
            powered.ValueRW.value = on;
        }

        // Relay lamps (structural changes, so after the queries).
        for (int i = 0; i < n; i++)
        {
            if (!em.HasComponent<PowerLamp>(nodes[i]))
                continue;
            PowerLamp lamp = em.GetComponentData<PowerLamp>(nodes[i]);
            Show(em, lamp.on, connected[i]);
            Show(em, lamp.off, !connected[i]);
        }

        nodes.Dispose();
        nodeBuildings.Dispose();
        nodePlaces.Dispose();
        range.Dispose();
        connected.Dispose();
        source.Dispose();
        open.Dispose();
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
