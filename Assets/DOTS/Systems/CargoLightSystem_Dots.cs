using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;

// Lights a cargo bot's hold lights (CargoLights_Authoring) to match how full it is: with 6 lights, a hold
// 1/3 full shows 2 green and 4 grey. Only touches the lights when the count changes.
[UpdateAfter(typeof(GathererSystem_Dots))]
public partial struct CargoLightSystem_Dots : ISystem
{
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<CargoLightsShown>();
    }

    public void OnUpdate(ref SystemState state)
    {
        var changes = new NativeList<int2>(Allocator.Temp); // (index into entities, lights to show)
        var entities = new NativeList<Entity>(Allocator.Temp);
        foreach (var (shown, lights, cargo, entity) in
                 SystemAPI.Query<RefRO<CargoLightsShown>, DynamicBuffer<CargoLight>, DynamicBuffer<CargoItem>>().WithEntityAccess())
        {
            float capacity = 0f;
            if (SystemAPI.HasComponent<OreCollector>(entity))
                capacity = SystemAPI.GetComponent<OreCollector>(entity).capacity;
            if (capacity <= 0f && SystemAPI.HasComponent<Gatherer>(entity))
                capacity = SystemAPI.GetComponent<Gatherer>(entity).capacity;
            float total = 0f;
            for (int i = 0; i < cargo.Length; i++)
                total += cargo[i].amount;
            float fill = capacity > 0f ? math.saturate(total / capacity) : 0f;
            int lit = total > 0.001f ? math.clamp((int)math.ceil(fill * lights.Length - 0.001f), 1, lights.Length) : 0;
            if (lit != shown.ValueRO.lit)
            {
                changes.Add(new int2(entities.Length, lit));
                entities.Add(entity);
            }
        }

        EntityManager em = state.EntityManager;
        for (int c = 0; c < changes.Length; c++)
        {
            Entity entity = entities[changes[c].x];
            int lit = changes[c].y;
            em.SetComponentData(entity, new CargoLightsShown { lit = lit });
            // Copy first: adding/removing DisableRendering on the parts invalidates the buffer.
            NativeArray<CargoLight> lights = em.GetBuffer<CargoLight>(entity).ToNativeArray(Allocator.Temp);
            for (int i = 0; i < lights.Length; i++)
            {
                Show(em, lights[i].on, i < lit);
                Show(em, lights[i].off, i >= lit);
            }
            lights.Dispose();
        }
        changes.Dispose();
        entities.Dispose();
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
