using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

// Turns gears, flywheels and drills and pumps pistons on everything that has MechanicalParts_Authoring.
// Runs before the transform systems so the parts' world positions update the same frame.
[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateBefore(typeof(TransformSystemGroup))]
public partial struct MechanicalPartsSystem_Dots : ISystem
{
    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        float t = (float)SystemAPI.Time.ElapsedTime;
        ComponentLookup<LocalTransform> transforms = SystemAPI.GetComponentLookup<LocalTransform>();

        foreach (DynamicBuffer<MechanicalPart> parts in SystemAPI.Query<DynamicBuffer<MechanicalPart>>())
        {
            for (int i = 0; i < parts.Length; i++)
            {
                MechanicalPart p = parts[i];
                if (!transforms.HasComponent(p.part))
                    continue;
                LocalTransform lt = transforms[p.part];
                if (p.kind == MechanicalPartKind.Spin)
                {
                    float angle = p.speed * t + p.phase * math.PI * 2f;
                    lt.Rotation = math.mul(quaternion.AxisAngle(p.axis, angle), p.baseRotation);
                }
                else
                {
                    float s = math.sin((t * p.frequency + p.phase) * math.PI * 2f);
                    lt.Position = p.basePosition + p.axis * (s * p.travel);
                }
                transforms[p.part] = lt;
            }
        }
    }
}
