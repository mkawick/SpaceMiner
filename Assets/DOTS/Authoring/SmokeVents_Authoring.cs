using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

// Put this on a building that smokes while it works (the refineries). It bakes every child named "Vent" or
// "Vent_<n>" in the model (the tops of its smokestacks) as a SmokeVent; RefinerySmoke puts smoke there.
public class SmokeVents_Authoring : MonoBehaviour
{
    private class Baker : Baker<SmokeVents_Authoring>
    {
        public override void Bake(SmokeVents_Authoring a)
        {
            Entity entity = GetEntity(TransformUsageFlags.Dynamic);
            DynamicBuffer<SmokeVent> vents = AddBuffer<SmokeVent>(entity);
            foreach (Transform t in a.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Vent" || t.name.StartsWith("Vent_"))
                    vents.Add(new SmokeVent { local = (float3)a.transform.InverseTransformPoint(t.position) });
            }
            if (vents.Length == 0)
                Debug.LogWarning(a.name + ": SmokeVents_Authoring found no Vent / Vent_<n> points in the model.");
        }
    }
}
