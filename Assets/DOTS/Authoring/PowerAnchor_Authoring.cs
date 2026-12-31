using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

// Put this on a generator's or power pole's root. It bakes where power arcs attach: the model's "LinkPoint"
// (the top of a pylon, a power pole's hub, a power plant's coil). Without one it uses Fallback Height.
public class PowerAnchor_Authoring : MonoBehaviour
{
    [Tooltip("Used when the model has no LinkPoint: height above the building's origin")]
    public float fallbackHeight = 6f;

    private class Baker : Baker<PowerAnchor_Authoring>
    {
        public override void Bake(PowerAnchor_Authoring a)
        {
            Vector3 offset = Vector3.up * a.fallbackHeight;
            foreach (Transform t in a.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("LinkPoint"))
                {
                    offset = a.transform.InverseTransformPoint(t.position);
                    break;
                }
            }
            Entity root = GetEntity(TransformUsageFlags.Dynamic);
            AddComponent(root, new PowerAnchor { offset = (float3)offset });
        }
    }
}
