using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;
using Random = UnityEngine.Random;

// Draws the power grid: an arc from every connected power pole to whatever powers it (a generator or another
// power pole), between their LinkPoints. Fernmark: crackling lightning. Postibule: a flowing aurora ribbon.
// Arcs appear and vanish with the power pole lamps. Now and then a few sparks (Fernmark) or a pinch of confetti
// (Postibule) pop off an arc. Attaches itself when play starts; to keep Inspector changes, add this component
// to an object in the scene yourself.
public class PowerArcs : MonoBehaviour
{
    [Header("Fernmark lightning")]
    public Color lightningCore = new Color(0.965f, 0.937f, 0.933f, 1f);   // #F6EFEE
    public Color lightningGlow = new Color(0.882f, 0.463f, 0.2f, 0.45f);   // #E17633
    public float lightningWidth = 0.35f;
    public float glowWidth = 1.6f;
    [Tooltip("How many times a second the bolt changes shape")]
    public float reshapePerSecond = 12f;
    [Tooltip("Sideways jitter as a fraction of the arc's length")]
    public float jitter = 0.035f;

    [Header("Postibule ribbon")]
    public Color ribbonColour = new Color(0.8f, 0.91f, 0.8f, 0.85f);      // #CCE8CC
    public float ribbonWidth = 0.5f;
    public float ribbonWave = 1.2f;
    public float ribbonSpeed = 2.5f;

    [Header("Sparks (Fernmark) and confetti (Postibule)")]
    [Tooltip("Seconds between bursts on each arc (random in this range)")]
    public Vector2 burstInterval = new Vector2(2f, 4f);
    public int sparksPerBurst = 6;
    public float sparkSpeed = 3f;
    public float sparkLife = 0.35f;
    public float sparkSize = 0.12f;
    public Color sparkColour = new Color(1f, 0.85f, 0.6f, 1f);
    public int confettiPerBurst = 5;
    public float confettiSpeed = 1.2f;
    public float confettiLife = 1.2f;
    public float confettiSize = 0.18f;
    public Color[] confettiColours =
    {
        new Color(0.8f, 0.91f, 0.8f, 1f),     // #CCE8CC
        new Color(0.965f, 0.937f, 0.933f, 1f), // #F6EFEE
        new Color(0.8f, 0.549f, 0.784f, 1f),   // #CC8CC8
    };

    [Header("Shape")]
    [Tooltip("How far the middle of an arc sags or lifts (fraction of its length; negative sags)")]
    public float lift = 0.06f;
    public int maxPoints = 40;

    private class Arc
    {
        public LineRenderer core, glow;
        public float nextReshape;
        public float nextBurst;
        public bool used;
    }

    private readonly Dictionary<Entity, Arc> arcs = new Dictionary<Entity, Arc>();
    private readonly List<Entity> stale = new List<Entity>();
    private Material material;
    private EntityQuery query;
    private World queryWorld;
    private Vector3[] points = new Vector3[64];
    private ParticleSystem sparks, confetti; // one shared system each: the pool for every arc's bursts

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AttachOnPlay()
    {
        if (FindAnyObjectByType<PowerArcs>() == null)
            new GameObject("Power Arcs").AddComponent<PowerArcs>();
    }

    private void LateUpdate()
    {
        foreach (Arc a in arcs.Values)
            a.used = false;

        if (GameEcs.Ready(out EntityManager em))
        {
            World w = World.DefaultGameObjectInjectionWorld;
            if (w != queryWorld)
            {
                queryWorld = w;
                query = em.CreateEntityQuery(ComponentType.ReadOnly<PowerNode>(), ComponentType.ReadOnly<Building>(),
                                             ComponentType.ReadOnly<LocalTransform>());
            }
            NativeArray<Entity> nodes = query.ToEntityArray(Allocator.Temp);
            for (int i = 0; i < nodes.Length; i++)
            {
                PowerNode node = em.GetComponentData<PowerNode>(nodes[i]);
                if (!node.connected || node.source == Entity.Null || !em.Exists(node.source) ||
                    !em.HasComponent<LocalTransform>(node.source))
                    continue;
                Vector3 from = Anchor(em, node.source);
                Vector3 to = Anchor(em, nodes[i]);
                bool lightning = em.GetComponentData<Building>(nodes[i]).faction != CombatFaction.PostibuleSanctuary;
                Arc arc = GetArc(nodes[i]);
                Draw(arc, from, to, lightning);
                MaybeBurst(arc, lightning);
            }
            nodes.Dispose();
        }

        stale.Clear();
        foreach (KeyValuePair<Entity, Arc> kv in arcs)
            if (!kv.Value.used)
                stale.Add(kv.Key);
        foreach (Entity e in stale)
        {
            Destroy(arcs[e].core.gameObject);
            arcs.Remove(e);
        }
    }

    private static Vector3 Anchor(EntityManager em, Entity e)
    {
        LocalTransform t = em.GetComponentData<LocalTransform>(e);
        float3 offset = em.HasComponent<PowerAnchor>(e) ? em.GetComponentData<PowerAnchor>(e).offset : new float3(0f, 6f, 0f);
        return t.TransformPoint(offset);
    }

    private Arc GetArc(Entity e)
    {
        if (!arcs.TryGetValue(e, out Arc a))
        {
            a = new Arc();
            GameObject go = new GameObject("Power Arc");
            go.transform.SetParent(transform, false);
            a.core = MakeLine(go);
            GameObject glowGo = new GameObject("Glow");
            glowGo.transform.SetParent(go.transform, false);
            a.glow = MakeLine(glowGo);
            arcs[e] = a;
        }
        a.used = true;
        return a;
    }

    private LineRenderer MakeLine(GameObject go)
    {
        if (material == null)
            material = new Material(Shader.Find("Sprites/Default")); // unlit, uses the line's own colours
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.sharedMaterial = material;
        lr.useWorldSpace = true;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.numCapVertices = 2;
        lr.numCornerVertices = 1;
        lr.textureMode = LineTextureMode.Stretch;
        return lr;
    }

    private void Draw(Arc a, Vector3 from, Vector3 to, bool lightning)
    {
        Vector3 d = to - from;
        float length = d.magnitude;
        if (length < 0.01f)
            return;
        Vector3 dir = d / length;
        Vector3 side = Vector3.Cross(dir, Vector3.up);
        if (side.sqrMagnitude < 0.001f)
            side = Vector3.right;
        side.Normalize();
        Vector3 up = Vector3.Cross(side, dir).normalized;
        int count = Mathf.Clamp(Mathf.CeilToInt(length / 1.5f), 8, Mathf.Min(maxPoints, points.Length));
        float t = Time.time;

        if (lightning)
        {
            if (Time.time < a.nextReshape && a.core.positionCount == count)
                return; // hold the shape until the next crackle
            a.nextReshape = Time.time + 1f / Mathf.Max(1f, reshapePerSecond);
            float amp = length * jitter;
            for (int i = 0; i < count; i++)
            {
                float u = i / (float)(count - 1);
                float envelope = Mathf.Sin(u * Mathf.PI); // pinned at both ends
                Vector3 p = from + d * u + up * (Mathf.Sin(u * Mathf.PI) * length * lift);
                if (i > 0 && i < count - 1)
                    p += (side * UnityEngine.Random.Range(-1f, 1f) + up * UnityEngine.Random.Range(-1f, 1f)) * amp * envelope;
                points[i] = p;
            }
            float flicker = UnityEngine.Random.value < 0.08f ? 1.8f : UnityEngine.Random.Range(0.8f, 1.1f);
            Set(a.core, count, lightningWidth * flicker, lightningCore);
            Set(a.glow, count, glowWidth * flicker, lightningGlow);
        }
        else
        {
            for (int i = 0; i < count; i++)
            {
                float u = i / (float)(count - 1);
                float envelope = Mathf.Sin(u * Mathf.PI);
                float wave = Mathf.Sin(u * Mathf.PI * 3f - t * ribbonSpeed) * ribbonWave * envelope;
                float wave2 = Mathf.Cos(u * Mathf.PI * 2f - t * ribbonSpeed * 0.7f) * ribbonWave * 0.5f * envelope;
                points[i] = from + d * u + up * (envelope * length * lift + wave2) + side * wave;
            }
            Color soft = ribbonColour;
            soft.a *= 0.3f;
            Set(a.core, count, ribbonWidth, ribbonColour);
            Set(a.glow, count, ribbonWidth * 4f, soft);
        }
    }

    // Every few seconds, a small burst somewhere along the middle of the arc, pushed a little outward.
    private void MaybeBurst(Arc a, bool lightning)
    {
        if (a.nextBurst == 0f)
        {
            a.nextBurst = Time.time + Random.Range(0f, burstInterval.y); // so arcs don't all pop together
            return;
        }
        if (Time.time < a.nextBurst)
            return;
        a.nextBurst = Time.time + Random.Range(burstInterval.x, burstInterval.y);

        int n = a.core.positionCount;
        if (n < 5)
            return;
        int i = Random.Range(n / 5, n - n / 5);
        Vector3 p = a.core.GetPosition(i);
        Vector3 along = (a.core.GetPosition(i + 1) - a.core.GetPosition(i - 1)).normalized;

        ParticleSystem ps = lightning ? Sparks() : Confetti();
        int count = lightning ? sparksPerBurst : confettiPerBurst;
        var emit = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        for (int k = 0; k < count; k++)
        {
            Vector3 outward = Vector3.ProjectOnPlane(Random.onUnitSphere, along).normalized;
            emit.position = p;
            if (lightning)
            {
                emit.velocity = (outward + along * Random.Range(-0.3f, 0.3f)) * sparkSpeed * Random.Range(0.6f, 1.2f);
                emit.startLifetime = sparkLife * Random.Range(0.7f, 1.2f);
                emit.startSize = sparkSize * Random.Range(0.7f, 1.2f);
                emit.startColor = sparkColour;
            }
            else
            {
                emit.velocity = outward * confettiSpeed * Random.Range(0.5f, 1f);
                emit.startLifetime = confettiLife * Random.Range(0.7f, 1.2f);
                emit.startSize = confettiSize * Random.Range(0.7f, 1.2f);
                emit.startColor = confettiColours.Length > 0 ? confettiColours[Random.Range(0, confettiColours.Length)] : Color.white;
                emit.rotation3D = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f));
            }
            ps.Emit(emit, 1);
        }
    }

    private ParticleSystem Sparks()
    {
        if (sparks == null)
        {
            sparks = MakeParticles("Power Sparks");
            ParticleSystemRenderer r = sparks.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch; // little streaks
            r.velocityScale = 0.06f;
            r.lengthScale = 1.5f;
            var drag = sparks.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 3f; // slow down fast, so they only travel a little way
        }
        return sparks;
    }

    private ParticleSystem Confetti()
    {
        if (confetti == null)
        {
            confetti = MakeParticles("Power Confetti");
            var main = confetti.main;
            main.startRotation3D = true;
            main.gravityModifier = 0.02f; // a gentle drift
            var spin = confetti.rotationOverLifetime;
            spin.enabled = true;
            spin.separateAxes = true;
            spin.x = new ParticleSystem.MinMaxCurve(-4f, 4f);
            spin.y = new ParticleSystem.MinMaxCurve(-4f, 4f);
            spin.z = new ParticleSystem.MinMaxCurve(-4f, 4f);
            var drag = confetti.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 1.5f;
            confetti.GetComponent<ParticleSystemRenderer>().alignment = ParticleSystemRenderSpace.Local;
        }
        return confetti;
    }

    private ParticleSystem MakeParticles(string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true; // keeps the system running; it only ever emits through Emit()
        main.duration = 1f;
        main.maxParticles = 600;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = ps.emission;
        emission.enabled = false; // bursts come only from Emit()
        var shape = ps.shape;
        shape.enabled = false;
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f)); // shrink away
        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        fade.color = g;
        ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
        if (material == null)
            material = new Material(Shader.Find("Sprites/Default"));
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        ps.Play();
        return ps;
    }

    private void Set(LineRenderer lr, int count, float width, Color colour)
    {
        lr.positionCount = count;
        for (int i = 0; i < count; i++)
            lr.SetPosition(i, points[i]);
        lr.widthMultiplier = width;
        lr.startColor = colour;
        lr.endColor = colour;
    }

    private void OnDestroy()
    {
        if (material != null)
            Destroy(material);
    }
}
