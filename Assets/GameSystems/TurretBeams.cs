using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;

// Draws turret beams (TurretBeam entities): a wide, wavy, colourful laser from the tower to its target that
// fades out over a third of a second. Colours per faction, from the project palette. Attaches itself at play.
public class TurretBeams : MonoBehaviour
{
    public float coreWidth = 0.7f;
    public float glowWidth = 2.4f;
    [Tooltip("How far the beam waves sideways")]
    public float waveAmplitude = 0.9f;
    public float waves = 3f;
    public float waveSpeed = 30f;
    public int points = 24;

    // Core start -> end, then glow, per faction.
    public Color postibuleStart = new Color(0.8f, 0.91f, 0.8f, 1f);   // #CCE8CC
    public Color postibuleEnd = new Color(0.8f, 0.549f, 0.784f, 1f);  // #CC8CC8
    public Color fernmarkStart = new Color(0.965f, 0.937f, 0.933f, 1f); // #F6EFEE
    public Color fernmarkEnd = new Color(0.882f, 0.463f, 0.2f, 1f);   // #E17633
    public Color grixStart = new Color(0.8f, 0.549f, 0.784f, 1f);     // #CC8CC8
    public Color grixEnd = new Color(0.404f, 0.075f, 0.318f, 1f);     // #671351

    private readonly List<(LineRenderer core, LineRenderer glow)> pool = new List<(LineRenderer, LineRenderer)>();
    private Material material;
    private EntityQuery query;
    private World queryWorld;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AttachOnPlay()
    {
        if (FindAnyObjectByType<TurretBeams>() == null)
            new GameObject("Turret Beams").AddComponent<TurretBeams>();
    }

    private void LateUpdate()
    {
        int used = 0;
        if (GameEcs.Ready(out EntityManager em))
        {
            World w = World.DefaultGameObjectInjectionWorld;
            if (w != queryWorld)
            {
                queryWorld = w;
                query = em.CreateEntityQuery(ComponentType.ReadOnly<TurretBeam>());
            }
            NativeArray<TurretBeam> beams = query.ToComponentDataArray<TurretBeam>(Allocator.Temp);
            for (int i = 0; i < beams.Length; i++)
                Draw(Line(used++), beams[i]);
            beams.Dispose();
        }
        for (int i = used; i < pool.Count; i++)
        {
            pool[i].core.enabled = false;
            pool[i].glow.enabled = false;
        }
    }

    private (LineRenderer core, LineRenderer glow) Line(int index)
    {
        while (pool.Count <= index)
        {
            GameObject go = new GameObject("Beam");
            go.transform.SetParent(transform, false);
            GameObject glowGo = new GameObject("Glow");
            glowGo.transform.SetParent(go.transform, false);
            pool.Add((MakeLine(go), MakeLine(glowGo)));
        }
        return pool[index];
    }

    private LineRenderer MakeLine(GameObject go)
    {
        if (material == null)
            material = new Material(Shader.Find("Sprites/Default"));
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.sharedMaterial = material;
        lr.useWorldSpace = true;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.numCapVertices = 3;
        return lr;
    }

    private void Draw((LineRenderer core, LineRenderer glow) line, TurretBeam beam)
    {
        Vector3 from = beam.from, to = beam.to;
        Vector3 d = to - from;
        float length = d.magnitude;
        if (length < 0.01f)
            return;
        Vector3 side = Vector3.Cross(d / length, Vector3.up);
        if (side.sqrMagnitude < 0.001f)
            side = Vector3.right;
        side.Normalize();

        float fade = 1f - Mathf.Clamp01(beam.age / Mathf.Max(0.01f, beam.life));
        int n = Mathf.Max(4, points);
        line.core.positionCount = n;
        line.glow.positionCount = n;
        float phase = Time.time * waveSpeed;
        for (int i = 0; i < n; i++)
        {
            float u = i / (float)(n - 1);
            float envelope = Mathf.Sin(u * Mathf.PI);
            Vector3 p = from + d * u + side * (Mathf.Sin(u * Mathf.PI * 2f * waves - phase) * waveAmplitude * envelope);
            line.core.SetPosition(i, p);
            line.glow.SetPosition(i, p);
        }

        (Color a, Color b) = beam.faction == CombatFaction.Fernmark ? (fernmarkStart, fernmarkEnd)
            : beam.faction == CombatFaction.Grix ? (grixStart, grixEnd) : (postibuleStart, postibuleEnd);
        a.a *= fade;
        b.a *= fade;
        line.core.startColor = a;
        line.core.endColor = b;
        line.core.widthMultiplier = coreWidth * (0.6f + 0.4f * fade);
        Color ga = a, gb = b;
        ga.a *= 0.35f;
        gb.a *= 0.35f;
        line.glow.startColor = ga;
        line.glow.endColor = gb;
        line.glow.widthMultiplier = glowWidth * (0.6f + 0.4f * fade);
        line.core.enabled = true;
        line.glow.enabled = true;
    }

    private void OnDestroy()
    {
        if (material != null)
            Destroy(material);
    }
}
