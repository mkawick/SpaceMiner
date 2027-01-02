using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.InputSystem;

// Upper-right radar map. A hex grid over the field, rotated so the ship's heading points up.
// Asteroids show only inside the ship's radar range. Zoom with the mouse wheel over the map,
// or with + and -. It attaches itself when play starts.
public class MinimapOverlay : MonoBehaviour
{
    public static bool PointerOverMap { get; private set; }

    [Header("Layout")]
    [Range(0.1f, 0.5f)] public float sizeOfScreenHeight = 0.32f;
    public float margin = 16f;

    [Header("Zoom: world units from the centre to the rim")]
    public float viewRadius = 1500f;
    public float minViewRadius = 300f;
    public float maxViewRadius = 6000f;
    [Range(0.05f, 0.5f)] public float zoomStep = 0.15f;

    [Header("Colours")]
    public Color gridColour = new Color(0.82f, 0.82f, 0.82f, 0.45f);
    [Tooltip("How strongly the grid shows. 1 = full gridColour alpha")]
    [Range(0.05f, 1f)] public float gridOpacity = 0.45f;
    [Tooltip("Grid line width in pixels. Below 1 the line stays 1 pixel but gets fainter, so it reads thinner")]
    [Range(0.25f, 2f)] public float gridLineWidth = 0.6f;
    [Tooltip("Below this hex size on screen (pixels), the grid fades out further so it doesn't turn into a solid mesh")]
    public float gridFadeBelowPixels = 40f;
    public Color borderColour = new Color(0.78f, 0.32f, 0.04f, 1f); // dark orange
    public Color backgroundColour = new Color(0.03f, 0.04f, 0.06f, 0.80f);
    public Color radarColour = new Color(0.10f, 0.16f, 0.22f, 0.70f);
    public Color shipColour = new Color(1f, 1f, 1f, 0.95f);
    public float borderWidth = 3f;

    [Header("Resource nodes")]
    [Tooltip("Half-size in pixels of the smallest node dot")]
    [Range(1f, 6f)] public float nodeSize = 2f;
    [Tooltip("Half-size in pixels of the biggest node dot (big rocks)")]
    [Range(1f, 10f)] public float nodeMaxSize = 3.5f;

    [Header("Resource filter (icons round the rim, 6 o'clock to 3 o'clock)")]
    public bool showFilter = true;
    [Range(6f, 20f)] public float filterIconRadius = 10f;
    public float filterGap = 8f;

    private const int CircleSegments = 96;

    private Material material;
    private World queryWorld;
    private EntityQuery playerQuery;
    private EntityQuery asteroidQuery;
    private EntityQuery configQuery;

    private Vector2[] asteroidPositions = new Vector2[0];
    private float[] asteroidRadii = new float[0];
    private ResourceType[] asteroidTypes = new ResourceType[0];
    private int asteroidCount;
    private float nextAsteroidRefresh;

    private GUIStyle labelStyle;
    private GUIStyle tooltipStyle;

    // -1 = all resources, otherwise the ResourceType shown alone.
    private int resourceFilter = -1;
    private int hoveredIcon = -1; // 0 = All, 1.. = ResourceType + 1
    private const int ResourceCount = 7;
    private const int IconCount = ResourceCount + 1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AttachOnPlay()
    {
        if (FindAnyObjectByType<MinimapOverlay>() == null)
            new GameObject("Minimap Overlay").AddComponent<MinimapOverlay>();
    }

    private bool EnsureQueries()
    {
        World world = World.DefaultGameObjectInjectionWorld;
        if (world == null || !world.IsCreated)
            return false;
        if (queryWorld == world)
            return true;

        EntityManager em = world.EntityManager;
        playerQuery = em.CreateEntityQuery(ComponentType.ReadOnly<InputData_Dots>(),
                                           ComponentType.ReadOnly<LocalTransform>(),
                                           ComponentType.ReadOnly<ShipRadar>());
        asteroidQuery = new EntityQueryBuilder(Allocator.Temp)
            .WithAll<AsteroidHex, AsteroidResource, LocalTransform>()
            .WithNone<DestroyedEntityTag_Dots>()
            .Build(em);
        configQuery = em.CreateEntityQuery(ComponentType.ReadOnly<AsteroidFieldConfig>());
        queryWorld = world;
        return true;
    }

    // Map layout in GUI space (origin top-left). The map moves left to make room for the filter icons at 3 o'clock.
    private void Layout(out Vector2 centre, out float radius)
    {
        radius = Screen.height * sizeOfScreenHeight * 0.5f;
        float extra = showFilter ? borderWidth + filterGap + filterIconRadius * 2f : 0f;
        centre = new Vector2(Screen.width - margin - extra - radius, margin + radius);
    }

    // Filter icon i (0 = All) in GUI space: anti-clockwise from 6 o'clock (straight down) to 3 o'clock (right).
    private Vector2 IconPosition(Vector2 centre, float radius, int i)
    {
        float ringRadius = radius + borderWidth + filterGap + filterIconRadius;
        float a = (Mathf.PI * 0.5f) * i / (IconCount - 1);
        return centre + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * ringRadius;
    }

    private void Update()
    {
        Layout(out Vector2 centre, out float radius);

        Mouse mouse = Mouse.current;
        Vector2 mouseGui = Vector2.zero;
        if (mouse != null)
        {
            Vector2 m = mouse.position.ReadValue();
            mouseGui = new Vector2(m.x, Screen.height - m.y);
        }

        hoveredIcon = -1;
        if (mouse != null && showFilter)
        {
            for (int i = 0; i < IconCount; i++)
            {
                if (Vector2.Distance(mouseGui, IconPosition(centre, radius, i)) <= filterIconRadius + 2f)
                {
                    hoveredIcon = i;
                    break;
                }
            }
            if (hoveredIcon >= 0 && mouse.leftButton.wasPressedThisFrame)
            {
                int picked = hoveredIcon - 1; // -1 = All
                resourceFilter = (picked == resourceFilter) ? -1 : picked; // clicking the shown resource again returns to All
            }
        }

        PointerOverMap = mouse != null && (Vector2.Distance(mouseGui, centre) <= radius || hoveredIcon >= 0);

        if (PointerOverMap)
        {
            float scroll = mouse.scroll.ReadValue().y;
            if (scroll != 0f)
                Zoom(-Mathf.Sign(scroll));
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.equalsKey.wasPressedThisFrame || keyboard.numpadPlusKey.wasPressedThisFrame)
                Zoom(-1f);
            if (keyboard.minusKey.wasPressedThisFrame || keyboard.numpadMinusKey.wasPressedThisFrame)
                Zoom(1f);
        }
    }

    // direction -1 = zoom in, +1 = zoom out
    private void Zoom(float direction)
    {
        viewRadius = Mathf.Clamp(viewRadius * (1f + zoomStep * direction), minViewRadius, maxViewRadius);
    }

    private void RefreshAsteroids()
    {
        if (Time.unscaledTime < nextAsteroidRefresh)
            return;
        nextAsteroidRefresh = Time.unscaledTime + 0.25f;

        NativeArray<LocalTransform> transforms = asteroidQuery.ToComponentDataArray<LocalTransform>(Allocator.Temp);
        NativeArray<AsteroidHex> hexes = asteroidQuery.ToComponentDataArray<AsteroidHex>(Allocator.Temp);
        NativeArray<AsteroidResource> resources = asteroidQuery.ToComponentDataArray<AsteroidResource>(Allocator.Temp);

        asteroidCount = transforms.Length;
        if (asteroidPositions.Length < asteroidCount)
        {
            asteroidPositions = new Vector2[asteroidCount];
            asteroidRadii = new float[asteroidCount];
            asteroidTypes = new ResourceType[asteroidCount];
        }
        for (int i = 0; i < asteroidCount; i++)
        {
            float3 p = transforms[i].Position;
            asteroidPositions[i] = new Vector2(p.x, p.z);
            asteroidRadii[i] = hexes[i].radius;
            asteroidTypes[i] = resources[i].type;
        }

        transforms.Dispose();
        hexes.Dispose();
        resources.Dispose();
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || !EnsureQueries())
            return;
        if (playerQuery.CalculateEntityCount() != 1 || configQuery.CalculateEntityCount() != 1)
            return;

        LocalTransform ship = playerQuery.GetSingleton<LocalTransform>();
        float radarRange = playerQuery.GetSingleton<ShipRadar>().range;
        AsteroidFieldConfig cfg = configQuery.GetSingleton<AsteroidFieldConfig>();
        RefreshAsteroids();
        EnsureMaterial();

        // Layout in GUI space (origin top-left).
        Layout(out Vector2 centre, out float radius);
        float scale = radius / viewRadius; // pixels per world unit

        Vector2 shipPos = new Vector2(ship.Position.x, ship.Position.z);
        float3 forward = ship.Forward();
        float heading = math.atan2(forward.x, forward.z); // 0 = facing +Z
        float cosH = Mathf.Cos(heading), sinH = Mathf.Sin(heading);

        // World (x, z) -> map pixels, rotated so the ship's heading points up.
        Vector2 ToMap(Vector2 world)
        {
            Vector2 d = world - shipPos;
            float x = d.x * cosH - d.y * sinH;
            float y = d.x * sinH + d.y * cosH;
            return centre + new Vector2(x, -y) * scale;
        }

        GL.PushMatrix();
        material.SetPass(0);
        GL.LoadPixelMatrix(0, Screen.width, Screen.height, 0);

        // Background, then the area the radar covers.
        DrawDisc(centre, radius, backgroundColour);
        float radarPixels = radarRange * scale;
        DrawDisc(centre, Mathf.Min(radarPixels, radius), radarColour);

        // Hex grid. Each edge is drawn once: edges 0-2 from every hex, plus the outer edges at the map rim.
        // Drawn as thin quads so the width can be tuned; under 1 pixel the line fades instead of shrinking.
        GL.Begin(GL.QUADS);
        float hexPixels = cfg.hexSize * scale;
        float lineThickness = Mathf.Max(1f, gridLineWidth);
        Color grid = gridColour;
        grid.a *= gridOpacity * Mathf.Min(1f, gridLineWidth) * Mathf.Clamp01(hexPixels / Mathf.Max(1f, gridFadeBelowPixels));
        GL.Color(grid);
        int2 shipHex = HexGrid.WorldToHex(new float2(shipPos.x, shipPos.y), cfg.hexSize);
        int rings = Mathf.CeilToInt(viewRadius / (1.5f * cfg.hexSize)) + 1;
        for (int dq = -rings; dq <= rings; dq++)
        {
            for (int dr = Mathf.Max(-rings, -dq - rings); dr <= Mathf.Min(rings, -dq + rings); dr++)
            {
                int2 hex = shipHex + new int2(dq, dr);
                if (!AsteroidFieldRules.IsInsideMap(cfg, hex))
                    continue;
                float2 c = HexGrid.HexToWorld(hex, cfg.hexSize);
                if (Vector2.Distance(new Vector2(c.x, c.y), shipPos) > viewRadius + cfg.hexSize * 2f)
                    continue;

                for (int edge = 0; edge < 6; edge++)
                {
                    if (edge >= 3 && AsteroidFieldRules.IsInsideMap(cfg, hex + HexGrid.EdgeNeighbour(edge)))
                        continue;
                    float2 c0 = c + HexGrid.Corner(edge, cfg.hexSize);
                    float2 c1 = c + HexGrid.Corner((edge + 1) % 6, cfg.hexSize);
                    Vector2 a = ToMap(new Vector2(c0.x, c0.y));
                    Vector2 b = ToMap(new Vector2(c1.x, c1.y));
                    if (ClipToCircle(centre, radius, ref a, ref b))
                        LineQuad(a, b, lineThickness);
                }
            }
        }
        GL.End();

        GL.Begin(GL.LINES);
        // The map's outer barrier, in the border colour, when it's in view.
        GL.Color(borderColour);
        Vector2 worldOrigin = ToMap(Vector2.zero);
        float barrierPixels = cfg.mapRadius * scale;
        if (Vector2.Distance(worldOrigin, centre) + radius > barrierPixels)
        {
            for (int i = 0; i < 360; i++)
            {
                float a0 = i * Mathf.PI * 2f / 360f, a1 = (i + 1) * Mathf.PI * 2f / 360f;
                Vector2 p0 = worldOrigin + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * barrierPixels;
                Vector2 p1 = worldOrigin + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * barrierPixels;
                if (ClipToCircle(centre, radius, ref p0, ref p1))
                {
                    GL.Vertex3(p0.x, p0.y, 0f);
                    GL.Vertex3(p1.x, p1.y, 0f);
                }
            }
        }

        // Radar range ring.
        if (radarPixels < radius)
        {
            GL.Color(new Color(0.55f, 0.80f, 1f, 0.35f));
            for (int i = 0; i < CircleSegments; i++)
            {
                Vector2 p0 = centre + Polar(i, radarPixels);
                Vector2 p1 = centre + Polar(i + 1, radarPixels);
                GL.Vertex3(p0.x, p0.y, 0f);
                GL.Vertex3(p1.x, p1.y, 0f);
            }
        }
        GL.End();

        // Asteroids inside radar range, coloured by resource.
        GL.Begin(GL.QUADS);
        float visible = Mathf.Min(radarRange, viewRadius);
        float visibleSqr = visible * visible;
        for (int i = 0; i < asteroidCount; i++)
        {
            if ((asteroidPositions[i] - shipPos).sqrMagnitude > visibleSqr)
                continue;
            if (resourceFilter >= 0 && (int)asteroidTypes[i] != resourceFilter)
                continue;
            Vector2 p = ToMap(asteroidPositions[i]);
            float h = Mathf.Clamp(asteroidRadii[i] * scale, nodeSize, Mathf.Max(nodeSize, nodeMaxSize));
            GL.Color(ResourceInfo.Colour(asteroidTypes[i]));
            GL.Vertex3(p.x - h, p.y - h, 0f);
            GL.Vertex3(p.x + h, p.y - h, 0f);
            GL.Vertex3(p.x + h, p.y + h, 0f);
            GL.Vertex3(p.x - h, p.y + h, 0f);
        }
        GL.End();

        // The ship, always at the centre, pointing up.
        GL.Begin(GL.TRIANGLES);
        GL.Color(shipColour);
        GL.Vertex3(centre.x, centre.y - 8f, 0f);
        GL.Vertex3(centre.x + 5f, centre.y + 6f, 0f);
        GL.Vertex3(centre.x - 5f, centre.y + 6f, 0f);
        GL.End();

        // Dark orange rim.
        DrawRing(centre, radius, radius + borderWidth, borderColour);

        // North marker on the rim (world +Z).
        Vector2 north = ToMap(shipPos + new Vector2(0f, 1f)) - centre;
        north = north.sqrMagnitude > 0f ? north.normalized : Vector2.down;
        Vector2 tip = centre + north * (radius + borderWidth);
        Vector2 side = new Vector2(-north.y, north.x) * 6f;
        GL.Begin(GL.TRIANGLES);
        GL.Color(borderColour);
        GL.Vertex3(tip.x + north.x * 10f, tip.y + north.y * 10f, 0f);
        GL.Vertex3(tip.x + side.x, tip.y + side.y, 0f);
        GL.Vertex3(tip.x - side.x, tip.y - side.y, 0f);
        GL.End();

        if (showFilter)
            DrawFilterIcons(centre, radius);

        GL.PopMatrix();

        if (labelStyle == null)
            labelStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 12 };
        labelStyle.normal.textColor = borderColour;
        Vector2 nLabel = tip + north * 20f;
        GUI.Label(new Rect(nLabel.x - 10f, nLabel.y - 10f, 20f, 20f), "N", labelStyle);
        labelStyle.normal.textColor = new Color(0.85f, 0.85f, 0.85f, 0.9f);
        float labelY = centre.y + radius + borderWidth + 2f;
        if (showFilter)
            labelY = IconPosition(centre, radius, 0).y + filterIconRadius + 4f; // below the All icon at 6 o'clock
        GUI.Label(new Rect(centre.x - radius, labelY, radius * 2f, 18f),
                  $"Radar {radarRange:N0}   View {viewRadius:N0}   Hex ({shipHex.x}, {shipHex.y})", labelStyle);

        // Hover text for the filter icons.
        if (showFilter && hoveredIcon >= 0)
        {
            if (tooltipStyle == null)
            {
                tooltipStyle = new GUIStyle(GUI.skin.box) { fontSize = 12, alignment = TextAnchor.MiddleCenter };
                tooltipStyle.normal.textColor = new Color(0.92f, 0.92f, 0.92f, 1f);
            }
            string resourceTip = hoveredIcon == 0 ? "All resources" : ResourceInfo.Name((ResourceType)(hoveredIcon - 1));
            Vector2 size = tooltipStyle.CalcSize(new GUIContent(resourceTip));
            size.x += 8f;
            Vector2 mp = Event.current.mousePosition;
            float x = Mathf.Min(mp.x - size.x - 6f, Screen.width - size.x - 2f); // left of the cursor, it sits near the screen edge
            GUI.Box(new Rect(Mathf.Max(2f, x), mp.y - size.y - 4f, size.x, size.y), resourceTip, tooltipStyle);
        }
    }

    // Round filter icons: All (a pie of every resource colour), then one disc per resource in its minimap colour.
    private void DrawFilterIcons(Vector2 centre, float radius)
    {
        for (int i = 0; i < IconCount; i++)
        {
            Vector2 p = IconPosition(centre, radius, i);
            bool selected = (i == 0 && resourceFilter < 0) || (i > 0 && resourceFilter == i - 1);
            bool hovered = i == hoveredIcon;
            float r = filterIconRadius;

            DrawDisc(p, r, backgroundColour);
            float inner = r - 3f;
            float alpha = selected ? 1f : (hovered ? 0.8f : 0.4f);
            if (i == 0)
            {
                for (int k = 0; k < ResourceCount; k++)
                {
                    Color c = ResourceInfo.Colour((ResourceType)k);
                    c.a = alpha;
                    DrawPieSlice(p, inner, k * 360f / ResourceCount, (k + 1) * 360f / ResourceCount, c);
                }
            }
            else
            {
                Color c = ResourceInfo.Colour((ResourceType)(i - 1));
                c.a = alpha;
                DrawDisc(p, inner, c);
            }
            Color ring = selected ? borderColour : new Color(borderColour.r, borderColour.g, borderColour.b, hovered ? 0.7f : 0.3f);
            DrawRing(p, r, r + (selected ? 2.5f : 1.5f), ring);
        }
    }

    private static void DrawPieSlice(Vector2 centre, float r, float fromDegrees, float toDegrees, Color colour)
    {
        GL.Begin(GL.TRIANGLES);
        GL.Color(colour);
        int steps = Mathf.Max(2, Mathf.CeilToInt((toDegrees - fromDegrees) / 6f));
        for (int s = 0; s < steps; s++)
        {
            float a0 = Mathf.Deg2Rad * (fromDegrees + (toDegrees - fromDegrees) * s / steps - 90f);
            float a1 = Mathf.Deg2Rad * (fromDegrees + (toDegrees - fromDegrees) * (s + 1) / steps - 90f);
            GL.Vertex3(centre.x, centre.y, 0f);
            GL.Vertex3(centre.x + Mathf.Cos(a0) * r, centre.y + Mathf.Sin(a0) * r, 0f);
            GL.Vertex3(centre.x + Mathf.Cos(a1) * r, centre.y + Mathf.Sin(a1) * r, 0f);
        }
        GL.End();
    }

    // A line segment as a quad of the given pixel thickness (call inside GL.Begin(GL.QUADS)).
    private static void LineQuad(Vector2 a, Vector2 b, float thickness)
    {
        Vector2 d = b - a;
        if (d.sqrMagnitude < 1e-6f)
            return;
        Vector2 n = new Vector2(-d.y, d.x).normalized * (thickness * 0.5f);
        GL.Vertex3(a.x + n.x, a.y + n.y, 0f);
        GL.Vertex3(b.x + n.x, b.y + n.y, 0f);
        GL.Vertex3(b.x - n.x, b.y - n.y, 0f);
        GL.Vertex3(a.x - n.x, a.y - n.y, 0f);
    }

    private static Vector2 Polar(int i, float r)
    {
        float a = i * Mathf.PI * 2f / CircleSegments;
        return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
    }

    private static void DrawDisc(Vector2 centre, float r, Color colour)
    {
        GL.Begin(GL.TRIANGLES);
        GL.Color(colour);
        for (int i = 0; i < CircleSegments; i++)
        {
            Vector2 p0 = centre + Polar(i, r);
            Vector2 p1 = centre + Polar(i + 1, r);
            GL.Vertex3(centre.x, centre.y, 0f);
            GL.Vertex3(p0.x, p0.y, 0f);
            GL.Vertex3(p1.x, p1.y, 0f);
        }
        GL.End();
    }

    private static void DrawRing(Vector2 centre, float inner, float outer, Color colour)
    {
        GL.Begin(GL.QUADS);
        GL.Color(colour);
        for (int i = 0; i < CircleSegments; i++)
        {
            Vector2 a0 = centre + Polar(i, inner), a1 = centre + Polar(i + 1, inner);
            Vector2 b0 = centre + Polar(i, outer), b1 = centre + Polar(i + 1, outer);
            GL.Vertex3(a0.x, a0.y, 0f);
            GL.Vertex3(b0.x, b0.y, 0f);
            GL.Vertex3(b1.x, b1.y, 0f);
            GL.Vertex3(a1.x, a1.y, 0f);
        }
        GL.End();
    }

    // Clips the segment a-b to a circle. Returns false when nothing of it is inside.
    private static bool ClipToCircle(Vector2 centre, float r, ref Vector2 a, ref Vector2 b)
    {
        Vector2 d = b - a, f = a - centre;
        float c = Vector2.Dot(f, f) - r * r;
        bool aInside = c <= 0f;
        bool bInside = (b - centre).sqrMagnitude <= r * r;
        if (aInside && bInside)
            return true;

        float aa = Vector2.Dot(d, d);
        if (aa < 1e-6f)
            return false;
        float bb = 2f * Vector2.Dot(f, d);
        float disc = bb * bb - 4f * aa * c;
        if (disc <= 0f)
            return false;

        float sq = Mathf.Sqrt(disc);
        float t0 = Mathf.Max((-bb - sq) / (2f * aa), 0f);
        float t1 = Mathf.Min((-bb + sq) / (2f * aa), 1f);
        if (t0 >= t1)
            return false;

        Vector2 start = a;
        a = start + d * t0;
        b = start + d * t1;
        return true;
    }

    private void EnsureMaterial()
    {
        if (material != null)
            return;
        material = new Material(Shader.Find("Hidden/Internal-Colored")) { hideFlags = HideFlags.HideAndDontSave };
        material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        material.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
        material.SetInt("_ZWrite", 0);
        material.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
    }

    private void OnDestroy()
    {
        PointerOverMap = false;
        if (material != null)
            Destroy(material);
        if (queryWorld != null && queryWorld.IsCreated)
        {
            playerQuery.Dispose();
            asteroidQuery.Dispose();
            configQuery.Dispose();
        }
    }
}
