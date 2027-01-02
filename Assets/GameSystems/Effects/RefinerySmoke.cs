using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.Rendering;

// Smoke from working refineries: a soft plume rises from every SmokeVent of a finished building that has power
// (or needs none, like the Grix). Each faction's plume looks like its industry:
//   Fernmark   grey coal smoke          Postibule  white vapour          Grix  pale orchid steam
// Attaches itself at play.
public class RefinerySmoke : MonoBehaviour
{
    [Tooltip("Puffs per second from each vent")]
    public float rate = 5f;
    public float lifetime = 4f;
    public float riseSpeed = 1.8f;
    public Vector2 startSize = new Vector2(1.2f, 2f);
    public float growth = 3f;

    public Color fernmark = new Color(0.42f, 0.38f, 0.35f, 0.55f);
    public Color postibule = new Color(0.965f, 0.937f, 0.933f, 0.45f); // #F6EFEE
    public Color grix = new Color(0.8f, 0.549f, 0.784f, 0.35f);        // #CC8CC8

    private readonly Dictionary<Entity, List<ParticleSystem>> plumes = new Dictionary<Entity, List<ParticleSystem>>();
    private readonly HashSet<Entity> seen = new HashSet<Entity>();
    private readonly List<Entity> gone = new List<Entity>();
    private Material material;
    private EntityQuery query;
    private World queryWorld;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AttachOnPlay()
    {
        if (FindAnyObjectByType<RefinerySmoke>() == null)
            new GameObject("Refinery Smoke").AddComponent<RefinerySmoke>();
    }

    private void LateUpdate()
    {
        World world = World.DefaultGameObjectInjectionWorld;
        if (world == null || !world.IsCreated)
            return;
        EntityManager em = world.EntityManager;
        if (queryWorld != world)
        {
            query = em.CreateEntityQuery(ComponentType.ReadOnly<SmokeVent>(), ComponentType.ReadOnly<Building>(),
                                         ComponentType.ReadOnly<LocalToWorld>());
            queryWorld = world;
        }

        seen.Clear();
        NativeArray<Entity> entities = query.ToEntityArray(Allocator.Temp);
        foreach (Entity e in entities)
        {
            seen.Add(e);
            Building b = em.GetComponentData<Building>(e);
            bool working = b.IsComplete && (!em.HasComponent<Powered>(e) || em.GetComponentData<Powered>(e).value);
            DynamicBuffer<SmokeVent> vents = em.GetBuffer<SmokeVent>(e, true);
            if (!plumes.TryGetValue(e, out List<ParticleSystem> list))
            {
                list = new List<ParticleSystem>();
                for (int i = 0; i < vents.Length; i++)
                    list.Add(MakePlume(b.faction));
                plumes[e] = list;
            }
            LocalToWorld ltw = em.GetComponentData<LocalToWorld>(e);
            for (int i = 0; i < list.Count && i < vents.Length; i++)
            {
                list[i].transform.position = Unity.Mathematics.math.transform(ltw.Value, vents[i].local);
                ParticleSystem.EmissionModule emission = list[i].emission;
                emission.enabled = working;
            }
        }
        entities.Dispose();

        // Buildings destroyed: let their last puffs drift away, then clean up.
        gone.Clear();
        foreach (KeyValuePair<Entity, List<ParticleSystem>> pair in plumes)
            if (!seen.Contains(pair.Key))
                gone.Add(pair.Key);
        foreach (Entity e in gone)
        {
            foreach (ParticleSystem ps in plumes[e])
            {
                ParticleSystem.EmissionModule emission = ps.emission;
                emission.enabled = false;
                Destroy(ps.gameObject, lifetime + 0.5f);
            }
            plumes.Remove(e);
        }
    }

    private ParticleSystem MakePlume(CombatFaction faction)
    {
        var go = new GameObject("Smoke");
        go.transform.SetParent(transform, false);
        go.transform.rotation = Quaternion.LookRotation(Vector3.up); // the cone points up
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        Color colour = faction == CombatFaction.Fernmark ? fernmark : faction == CombatFaction.Grix ? grix : postibule;
        ParticleSystem.MainModule main = ps.main;
        main.duration = 5f;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.8f, lifetime * 1.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(riseSpeed * 0.7f, riseSpeed * 1.3f);
        main.startSize = new ParticleSystem.MinMaxCurve(startSize.x, startSize.y);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = colour;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 200;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = rate;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 12f;
        shape.radius = 0.25f;

        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, growth));

        ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;

        ParticleSystem.RotationOverLifetimeModule spin = ps.rotationOverLifetime;
        spin.enabled = true;
        spin.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);

        ParticleSystem.NoiseModule noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.4f;
        noise.frequency = 0.3f;

        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.material = SmokeMaterial();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        ps.Play();
        return ps;
    }

    // A soft round puff, alpha-blended, made once in code.
    private Material SmokeMaterial()
    {
        if (material != null)
            return material;
        const int n = 64;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * (3f - 2f * a)));
            }
        tex.Apply();
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null)
            shader = Shader.Find("Sprites/Default");
        material = new Material(shader) { name = "Smoke (runtime)", mainTexture = tex };
        if (material.HasProperty("_BaseMap"))
            material.SetTexture("_BaseMap", tex);
        if (material.HasProperty("_Surface"))
        {
            material.SetFloat("_Surface", 1f); // transparent
            material.SetFloat("_Blend", 0f);   // alpha
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", 0);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        }
        material.renderQueue = (int)RenderQueue.Transparent;
        return material;
    }
}
