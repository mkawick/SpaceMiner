using Unity.Entities;
using UnityEngine;

// Put this on a power pole's root. It finds the model's status lamp, two parts in the same place:
//   Lamp_On   shown while the power pole is connected to a generator (directly or through other power poles)
//   Lamp_Off  shown while it isn't
// PowerNetworkSystem switches between them.
public class PowerLamp_Authoring : MonoBehaviour
{
    private class Baker : Baker<PowerLamp_Authoring>
    {
        public override void Bake(PowerLamp_Authoring a)
        {
            Transform on = null, off = null;
            foreach (Transform t in a.GetComponentsInChildren<Transform>(true))
            {
                if (on == null && t.name.StartsWith("Lamp_On")) on = t;
                else if (off == null && t.name.StartsWith("Lamp_Off")) off = t;
            }
            if (on == null || off == null)
            {
                Debug.LogWarning(a.name + ": PowerLamp_Authoring found no Lamp_On / Lamp_Off parts in the model.");
                return;
            }
            Entity root = GetEntity(TransformUsageFlags.Dynamic);
            AddComponent(root, new PowerLamp
            {
                on = GetEntity(on, TransformUsageFlags.Renderable),
                off = GetEntity(off, TransformUsageFlags.Renderable)
            });
        }
    }
}
