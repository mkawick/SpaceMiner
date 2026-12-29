using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

// Put this on a turret building's root (the Watchtower). It bakes where the shot leaves the model: the child
// named "FiringPoint" (or "FiringPoint_<something>"). Without one it uses Fallback Muzzle.
public class TurretMount_Authoring : MonoBehaviour
{
    [Tooltip("Used when the model has no FiringPoint: in the building's own space")]
    public Vector3 fallbackMuzzle = new Vector3(0f, 10.6f, 1f);

    private class Baker : Baker<TurretMount_Authoring>
    {
        public override void Bake(TurretMount_Authoring a)
        {
            Vector3 muzzle = a.fallbackMuzzle;
            foreach (Transform t in a.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "FiringPoint" || t.name.StartsWith("FiringPoint_"))
                {
                    muzzle = a.transform.InverseTransformPoint(t.position);
                    break;
                }
            }
            AddComponent(GetEntity(TransformUsageFlags.Dynamic), new TurretMount { muzzle = (float3)muzzle });
        }
    }
}
