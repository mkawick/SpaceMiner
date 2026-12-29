using System.Collections.Generic;
using Unity.Entities;
using UnityEngine;

// Put this on a cargo bot's root (the Postibule Bärare). It finds the model's hold lights, numbered front to back:
//   CargoLight_00_On / CargoLight_00_Off, CargoLight_01_On / _Off, ...
// CargoLightSystem lights them in order as the hold fills: green = full cells, grey = empty.
public class CargoLights_Authoring : MonoBehaviour
{
    private class Baker : Baker<CargoLights_Authoring>
    {
        public override void Bake(CargoLights_Authoring a)
        {
            var on = new SortedDictionary<string, Transform>();
            var off = new SortedDictionary<string, Transform>();
            foreach (Transform t in a.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("CargoLight_"))
                    continue;
                if (t.name.EndsWith("_On")) on[t.name.Substring(0, t.name.Length - 3)] = t;
                else if (t.name.EndsWith("_Off")) off[t.name.Substring(0, t.name.Length - 4)] = t;
            }
            if (on.Count == 0)
            {
                Debug.LogWarning(a.name + ": CargoLights_Authoring found no CargoLight_NN_On / _Off parts in the model.");
                return;
            }
            Entity root = GetEntity(TransformUsageFlags.Dynamic);
            DynamicBuffer<CargoLight> lights = AddBuffer<CargoLight>(root);
            foreach (KeyValuePair<string, Transform> pair in on)
            {
                off.TryGetValue(pair.Key, out Transform offPart);
                lights.Add(new CargoLight
                {
                    on = GetEntity(pair.Value, TransformUsageFlags.Renderable),
                    off = offPart != null ? GetEntity(offPart, TransformUsageFlags.Renderable) : Entity.Null
                });
            }
            AddComponent(root, new CargoLightsShown { lit = -1 });
        }
    }
}
