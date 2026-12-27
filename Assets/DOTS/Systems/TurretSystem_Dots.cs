using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

// Defensive turrets (the Watchtower). A finished turret fires a beam at the nearest pirate within range, as
// long as its building is powered (Fernmark and Postibule; Grix towers carry their own generator). The beam
// hits at once: damage goes straight to the target's Health, and a TurretBeam entity lets TurretBeams draw
// it for a moment. Other factions aren't targeted until faction combat exists.
[BurstCompile]
[UpdateAfter(typeof(PowerNetworkSystem_Dots))]
public partial struct TurretSystem_Dots : ISystem
{
    private const float BeamLife = 0.35f;

    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<Turret>();
    }

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        float dt = SystemAPI.Time.DeltaTime;
        var ecb = new EntityCommandBuffer(Allocator.Temp);

        // Age the beams already drawn.
        foreach (var (beam, entity) in SystemAPI.Query<RefRW<TurretBeam>>().WithEntityAccess())
        {
            beam.ValueRW.age += dt;
            if (beam.ValueRO.age >= beam.ValueRO.life)
                ecb.DestroyEntity(entity);
        }

        var targets = new NativeList<Entity>(Allocator.Temp);
        var places = new NativeList<float3>(Allocator.Temp);
        var radii = new NativeList<float>(Allocator.Temp);
        foreach (var (target, transform, entity) in
                 SystemAPI.Query<RefRO<Targetable>, RefRO<LocalTransform>>().WithAll<Health>().WithNone<DestroyedEntityTag_Dots>().WithEntityAccess())
        {
            if (target.ValueRO.faction != CombatFaction.Pirates)
                continue;
            targets.Add(entity);
            places.Add(transform.ValueRO.Position);
            radii.Add(target.ValueRO.radius);
        }

        foreach (var (turret, building, transform, entity) in
                 SystemAPI.Query<RefRW<Turret>, RefRO<Building>, RefRO<LocalTransform>>().WithEntityAccess())
        {
            turret.ValueRW.timer -= dt;
            if (!building.ValueRO.IsComplete)
                continue;
            if (SystemAPI.HasComponent<Powered>(entity) && !SystemAPI.GetComponent<Powered>(entity).value)
                continue; // no power: dark and silent
            if (turret.ValueRO.timer > 0f || targets.Length == 0)
                continue;

            float3 at = transform.ValueRO.Position;
            int best = -1;
            float bestSqr = float.MaxValue;
            for (int i = 0; i < targets.Length; i++)
            {
                float reach = turret.ValueRO.range + radii.ElementAt(i);
                float dSqr = math.distancesq(places.ElementAt(i).xz, at.xz);
                if (dSqr <= reach * reach && dSqr < bestSqr)
                {
                    bestSqr = dSqr;
                    best = i;
                }
            }
            if (best < 0)
                continue;

            turret.ValueRW.timer = turret.ValueRO.interval;
            Entity victim = targets.ElementAt(best);
            RefRW<Health> health = SystemAPI.GetComponentRW<Health>(victim);
            health.ValueRW.current = math.max(0f, health.ValueRO.current - turret.ValueRO.damage);

            Entity beam = ecb.CreateEntity();
            ecb.AddComponent(beam, new TurretBeam
            {
                from = at + new float3(0f, turret.ValueRO.muzzleHeight * transform.ValueRO.Scale, 0f),
                to = places.ElementAt(best),
                faction = building.ValueRO.faction,
                age = 0f,
                life = BeamLife
            });
        }

        ecb.Playback(state.EntityManager);
        ecb.Dispose();
        targets.Dispose();
        places.Dispose();
        radii.Dispose();
    }
}
