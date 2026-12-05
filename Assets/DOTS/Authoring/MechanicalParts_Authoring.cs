using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

// Put this on a building or unit root. It finds its moving parts by name and the game animates them:
//
//   Spin_X_<name>, Spin_Y_<name>, Spin_Z_<name>   turn round the model's X, Y or Z axis (as named in Blender;
//                                                   the model faces Blender -Y = Unity +Z)
//   Piston_<name>                                 slides up and down
//
// Names containing "Drill" or "Flywheel" turn at their own speeds below. Each part gets its own phase
// so a row of pistons doesn't move in step. The parts' pivots come from the model.
public class MechanicalParts_Authoring : MonoBehaviour
{
    [Header("Spinning parts (degrees per second)")]
    public float gearSpeed = 40f;
    public float flywheelSpeed = 110f;
    public float drillSpeed = 720f;

    [Header("Pistons")]
    [Tooltip("How far a piston rod travels, up and down from where it sits in the model (model units)")]
    public float pistonTravel = 0.45f;
    public float pistonCyclesPerSecond = 0.6f;

    private class Baker : Baker<MechanicalParts_Authoring>
    {
        public override void Bake(MechanicalParts_Authoring a)
        {
            Entity root = GetEntity(TransformUsageFlags.Dynamic);
            DynamicBuffer<MechanicalPart> parts = AddBuffer<MechanicalPart>(root);
            Transform rootTransform = a.transform;
            int index = 0;
            foreach (Transform t in a.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name;
                bool spin = n.StartsWith("Spin_") && n.Length > 6;
                bool piston = n.StartsWith("Piston_");
                if ((!spin && !piston) || t.parent == null)
                    continue;

                // Blender axes in the model's frame, as they arrive in Unity: X -> X, Y -> -Z, Z -> Y (up).
                Vector3 modelAxis = Vector3.up;
                if (spin)
                {
                    char c = char.ToUpperInvariant(n[5]);
                    modelAxis = c == 'X' ? Vector3.right : c == 'Y' ? Vector3.back : Vector3.up;
                }
                // The animation works in the part's parent space, so turn the axis into that space.
                Vector3 axisInParent = t.parent.InverseTransformDirection(rootTransform.TransformDirection(modelAxis)).normalized;

                float speed = a.gearSpeed;
                if (n.Contains("Drill")) speed = a.drillSpeed;
                else if (n.Contains("Flywheel")) speed = a.flywheelSpeed;

                parts.Add(new MechanicalPart
                {
                    part = GetEntity(t, TransformUsageFlags.Dynamic),
                    kind = spin ? MechanicalPartKind.Spin : MechanicalPartKind.Piston,
                    axis = axisInParent,
                    speed = math.radians(speed) * (index % 2 == 0 ? 1f : -1f), // mirrored pairs turn opposite ways
                    travel = a.pistonTravel,
                    frequency = a.pistonCyclesPerSecond,
                    phase = (index * 0.37f) % 1f,
                    basePosition = t.localPosition,
                    baseRotation = t.localRotation
                });
                index++;
            }
        }
    }
}

public enum MechanicalPartKind : byte { Spin = 0, Piston = 1 }

[InternalBufferCapacity(4)]
public struct MechanicalPart : IBufferElementData
{
    public Entity part;
    public MechanicalPartKind kind;
    public float3 axis;          // in the part's parent space
    public float speed;          // radians per second (spin)
    public float travel;         // model units (piston)
    public float frequency;      // cycles per second (piston)
    public float phase;          // 0..1
    public float3 basePosition;  // the part's local position in the model
    public quaternion baseRotation;
}
