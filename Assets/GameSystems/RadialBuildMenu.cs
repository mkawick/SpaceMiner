using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.InputSystem;

// Hold B: a ring of buildings appears around the cursor. Release over one to pick it, then a
// ghost follows the mouse: green where it can go, red where it can't. Left-click to place
// (hold Shift to place several), right-click or Esc to cancel. Attaches itself when play starts.
[DefaultExecutionOrder(-10)]
public class RadialBuildMenu : MonoBehaviour
{
    public float ringRadius = 110f;
    public float slotRadius = 34f;
    public float deadZone = 30f;

    private enum Mode { None, Radial, Placing }

    private struct Slot
    {
        public string title;
        public string subtitle;
        public bool enabled;
        public BuildingId id;
    }

    private Mode mode;
    private Vector2 menuCentre;
    private int hovered = -1;
    private Slot[] slots;
    private BuildingId placingId;

    private Vector3 ghostPosition;
    private bool ghostOnGround;
    private bool ghostValid;
    private string ghostProblem;

    private Vector2[] asteroidPositions = new Vector2[0];
    private float[] asteroidRadii = new float[0];
    private int asteroidCount;
    private float nextAsteroidRefresh;

    private GUIStyle titleStyle, smallStyle, tipStyle;

    // Power grid shown while placing a generator or power pole.
    private struct GridNode { public Vector3 position; public float range; public bool connected; }
    private readonly List<GridNode> grid = new List<GridNode>();
    private static readonly Color PowerOn = new Color(0.882f, 0.463f, 0.2f, 0.9f);   // #E17633
    private static readonly Color PowerOff = new Color(0.965f, 0.937f, 0.933f, 0.35f); // #F6EFEE, faint

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AttachOnPlay()
    {
        if (FindAnyObjectByType<RadialBuildMenu>() == null)
            new GameObject("Radial Build Menu").AddComponent<RadialBuildMenu>();
    }

    // A build menu slot for a building, greyed out when Bot Config switches it off,
    // or (refinery) until the player has a finished storage depot.
    private static Slot BuildingSlot(BuildingId id, CombatFaction faction)
    {
        bool allowed = BotConfig.Rules.Allows(id);
        string subtitle = allowed ? FactionNames.English(id) : "off (Bot Config)";
        if (allowed && id == BuildingId.Refinery && !GameEcs.HasCompleted(BuildingId.Storage, faction))
        {
            allowed = false;
            subtitle = "needs a " + FactionNames.Name(BuildingId.Storage, faction);
        }
        if (allowed && id == BuildingId.PowerPole && !GameEcs.HasCompleted(BuildingId.Generator, faction))
        {
            allowed = false;
            subtitle = "needs a " + FactionNames.Name(BuildingId.Generator, faction);
        }
        return new Slot
        {
            title = FactionNames.Name(id, faction),
            subtitle = subtitle,
            enabled = allowed,
            id = id
        };
    }

    private void BuildSlots()
    {
        CombatFaction faction = GameEcs.PlayerFaction;
        var list = new List<Slot>
        {
            BuildingSlot(BuildingId.WorkerFactory, faction),
            BuildingSlot(BuildingId.Storage, faction),
            BuildingSlot(BuildingId.Refinery, faction),
        };
        if (PowerRules.UsesPower(faction)) // Grix ships have their own generators
        {
            list.Add(BuildingSlot(BuildingId.Generator, faction));
            list.Add(BuildingSlot(BuildingId.PowerPole, faction));
        }
        list.Add(BuildingSlot(BuildingId.Watchtower, faction));
        list.Add(new Slot { title = "Radar", subtitle = "coming soon" });
        slots = list.ToArray();
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (keyboard == null || mouse == null)
            return;

        switch (mode)
        {
            case Mode.None:
                if (keyboard.bKey.wasPressedThisFrame && GameEcs.TryGetCatalog(out _))
                {
                    BuildSlots();
                    mode = Mode.Radial;
                    Vector2 m = GameInput.MouseGui();
                    float edge = ringRadius + slotRadius + 30f;
                    menuCentre = new Vector2(Mathf.Clamp(m.x, edge, Screen.width - edge), Mathf.Clamp(m.y, edge, Screen.height - edge));
                }
                break;

            case Mode.Radial:
                hovered = SlotUnderPointer();
                if (keyboard.escapeKey.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)
                {
                    mode = Mode.None;
                    GameInput.ClickConsumedFrame = Time.frameCount;
                }
                else if (keyboard.bKey.wasReleasedThisFrame)
                {
                    if (hovered >= 0 && slots[hovered].enabled)
                    {
                        placingId = slots[hovered].id;
                        mode = Mode.Placing;
                    }
                    else
                    {
                        mode = Mode.None;
                    }
                }
                break;

            case Mode.Placing:
                UpdateGhost();
                if (keyboard.escapeKey.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)
                {
                    mode = Mode.None;
                    GameInput.ClickConsumedFrame = Time.frameCount;
                }
                else if (mouse.leftButton.wasPressedThisFrame && !GameInput.PointerOverUI())
                {
                    GameInput.ClickConsumedFrame = Time.frameCount;
                    if (ghostValid)
                    {
                        RequestBuilding();
                        if (!GameInput.ShiftHeld())
                            mode = Mode.None;
                    }
                }
                break;
        }

        GameInput.BuildMenuBusy = mode != Mode.None;
    }

    private int SlotUnderPointer()
    {
        Vector2 d = GameInput.MouseGui() - menuCentre;
        if (d.magnitude < deadZone)
            return -1;
        int best = -1;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < slots.Length; i++)
        {
            float distance = Vector2.Distance(GameInput.MouseGui(), SlotCentre(i));
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = i;
            }
        }
        return best;
    }

    private Vector2 SlotCentre(int i)
    {
        float angle = -Mathf.PI * 0.5f + i * Mathf.PI * 2f / slots.Length; // first slot at the top
        return menuCentre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * ringRadius;
    }

    private void UpdateGhost()
    {
        ghostOnGround = GameInput.MouseToGround(out ghostPosition);
        ghostValid = false;
        ghostProblem = null;
        if (!ghostOnGround)
            return;
        if (!GameEcs.Ready(out EntityManager em) || !GameEcs.TryGetCatalog(out BuildCatalog catalog) ||
            !GameEcs.TryGetPlayer(out Entity player, out LocalTransform ship))
        {
            ghostProblem = "Waiting for the game to load";
            return;
        }

        float radius = catalog.RadiusOf(placingId);
        Vector2 at = new Vector2(ghostPosition.x, ghostPosition.z);

        if (Vector2.Distance(at, new Vector2(ship.Position.x, ship.Position.z)) > catalog.placementRange)
        {
            ghostProblem = "Too far from your ship";
            return;
        }

        RefreshAsteroids();
        for (int i = 0; i < asteroidCount; i++)
        {
            if (Vector2.Distance(at, asteroidPositions[i]) < radius + asteroidRadii[i])
            {
                ghostProblem = "Too close to an asteroid";
                return;
            }
        }

        NativeArray<Building> buildings = GameEcs.BuildingQuery.ToComponentDataArray<Building>(Allocator.Temp);
        NativeArray<LocalTransform> places = GameEcs.BuildingQuery.ToComponentDataArray<LocalTransform>(Allocator.Temp);
        for (int i = 0; i < buildings.Length; i++)
        {
            if (Vector2.Distance(at, new Vector2(places[i].Position.x, places[i].Position.z)) < radius + buildings[i].radius)
            {
                ghostProblem = "Too close to another building";
                break;
            }
        }
        buildings.Dispose();
        places.Dispose();
        if (ghostProblem != null)
            return;

        if (!catalog.freeBuild)
        {
            DynamicBuffer<CargoItem> cargo = em.GetBuffer<CargoItem>(player, true);
            if (!catalog.CostOf(placingId, GameEcs.Tuning(GameEcs.PlayerFaction)).CanAfford(cargo))
            {
                ghostProblem = "Not enough resources";
                return;
            }
        }

        ghostValid = true;
    }

    private void RefreshAsteroids()
    {
        if (Time.unscaledTime < nextAsteroidRefresh)
            return;
        nextAsteroidRefresh = Time.unscaledTime + 0.5f;

        NativeArray<LocalTransform> transforms = GameEcs.AsteroidQuery.ToComponentDataArray<LocalTransform>(Allocator.Temp);
        NativeArray<AsteroidHex> hexes = GameEcs.AsteroidQuery.ToComponentDataArray<AsteroidHex>(Allocator.Temp);
        asteroidCount = transforms.Length;
        if (asteroidPositions.Length < asteroidCount)
        {
            asteroidPositions = new Vector2[asteroidCount];
            asteroidRadii = new float[asteroidCount];
        }
        for (int i = 0; i < asteroidCount; i++)
        {
            asteroidPositions[i] = new Vector2(transforms[i].Position.x, transforms[i].Position.z);
            asteroidRadii[i] = hexes[i].radius;
        }
        transforms.Dispose();
        hexes.Dispose();
    }

    private void RequestBuilding()
    {
        if (!GameEcs.Ready(out EntityManager em) || !GameEcs.TryGetPlayer(out _, out LocalTransform ship))
            return;
        // Face the new building toward the ship.
        float3 toShip = ship.Position - (float3)ghostPosition;
        toShip.y = 0f;
        Entity request = em.CreateEntity();
        em.AddComponentData(request, new BuildRequest
        {
            id = placingId,
            position = ghostPosition,
            rotation = quaternion.LookRotationSafe(toShip, math.up())
        });
    }

    private void OnGUI()
    {
        if (mode == Mode.None || Event.current.type != EventType.Repaint)
            return;
        EnsureStyles();

        if (mode == Mode.Radial)
            DrawRadial();
        else
            DrawGhost();
    }

    private void DrawRadial()
    {
        Color orange = new Color(0.78f, 0.32f, 0.04f, 1f);
        GLDraw.Begin();
        GLDraw.Disc(menuCentre, ringRadius + slotRadius + 14f, new Color(0.03f, 0.04f, 0.06f, 0.55f), 64);
        GLDraw.Ring(menuCentre, ringRadius - 1f, ringRadius + 1f, new Color(0.8f, 0.8f, 0.8f, 0.25f), 64);
        for (int i = 0; i < slots.Length; i++)
        {
            Vector2 c = SlotCentre(i);
            bool hot = i == hovered;
            Color fill = slots[i].enabled
                ? (hot ? new Color(0.78f, 0.32f, 0.04f, 0.9f) : new Color(0.12f, 0.18f, 0.24f, 0.95f))
                : new Color(0.15f, 0.15f, 0.15f, hot ? 0.9f : 0.7f);
            GLDraw.Disc(c, slotRadius, fill);
            GLDraw.Ring(c, slotRadius, slotRadius + 2f, slots[i].enabled ? orange : new Color(0.4f, 0.4f, 0.4f, 1f));
        }
        GLDraw.End();

        GUI.Label(new Rect(menuCentre.x - 60f, menuCentre.y - 10f, 120f, 20f), "Build", titleStyle);
        for (int i = 0; i < slots.Length; i++)
        {
            Vector2 c = SlotCentre(i);
            titleStyle.normal.textColor = slots[i].enabled ? Color.white : new Color(0.6f, 0.6f, 0.6f);
            GUI.Label(new Rect(c.x - 70f, c.y - 16f, 140f, 18f), slots[i].title, titleStyle);
            GUI.Label(new Rect(c.x - 70f, c.y + 1f, 140f, 16f), slots[i].subtitle, smallStyle);
        }
        titleStyle.normal.textColor = Color.white;
    }

    private void DrawGhost()
    {
        if (!ghostOnGround || !GameEcs.TryGetCatalog(out BuildCatalog catalog))
            return;
        Color colour = ghostValid ? new Color(0.3f, 1f, 0.45f, 0.95f) : new Color(1f, 0.3f, 0.25f, 0.95f);

        GLDraw.Begin();
        if (GameEcs.TryGetPlayer(out _, out LocalTransform ship))
            GLDraw.WorldCircle(ship.Position, catalog.placementRange, new Color(1f, 1f, 1f, 0.35f), 1.5f, 72, dashed: true);
        GLDraw.WorldCircle(ghostPosition, catalog.RadiusOf(placingId), colour, 3f, 48);
        GLDraw.WorldCircle(ghostPosition, catalog.RadiusOf(placingId) * 0.15f, colour, 2f, 16);

        // Generators and power poles: the grid so far, and how far the new one will reach.
        string powerText = null;
        if (PowerRules.IsPowerBuilding(placingId))
        {
            RefreshGrid();
            bool connects = placingId == BuildingId.Generator;
            foreach (GridNode node in grid)
            {
                GLDraw.WorldCircle(node.position, node.range, node.connected ? PowerOn * new Color(1f, 1f, 1f, 0.45f) : PowerOff, 1.5f, 96, dashed: true);
                if (node.connected && Vector2.Distance(new Vector2(node.position.x, node.position.z), new Vector2(ghostPosition.x, ghostPosition.z)) <= node.range)
                    connects = true;
            }
            float range = catalog.PowerRangeOf(placingId);
            GLDraw.WorldCircle(ghostPosition, range, connects ? PowerOn : PowerOff, 2.5f, 96);
            powerText = $"Power range {range:0}" + (placingId == BuildingId.PowerPole ? (connects ? " - connected" : " - out of reach of the grid") : "");
            if (placingId == BuildingId.Generator)
                powerText += $"\nSupplies {catalog.GeneratorOutput(GameEcs.Tuning(GameEcs.PlayerFaction)):0} power";
        }
        GLDraw.End();

        CombatFaction faction = GameEcs.PlayerFaction;
        string cost = catalog.freeBuild ? "Free (testing)" : GameEcs.CostText(catalog.CostOf(placingId, GameEcs.Tuning(faction)));
        string text = $"{FactionNames.Name(placingId, faction)} ({FactionNames.English(placingId)})\n{cost}";
        if (powerText != null)
            text += "\n" + powerText;
        float draw = catalog.PowerDrawOf(placingId);
        if (draw > 0f)
            text += $"\nNeeds {draw:0} power from a grid in range";
        if (!ghostValid && ghostProblem != null)
            text += "\n" + ghostProblem;
        Vector2 m = GameInput.MouseGui();
        tipStyle.normal.textColor = ghostValid ? Color.white : new Color(1f, 0.6f, 0.55f);
        GUI.Label(new Rect(m.x + 18f, m.y + 12f, 280f, 80f), text, tipStyle);
    }

    // The player's generators and power poles, with their current range and whether they're connected.
    private void RefreshGrid()
    {
        grid.Clear();
        if (!GameEcs.Ready(out EntityManager em))
            return;
        CombatFaction faction = GameEcs.PlayerFaction;
        NativeArray<Entity> entities = GameEcs.BuildingQuery.ToEntityArray(Allocator.Temp);
        for (int i = 0; i < entities.Length; i++)
        {
            if (!em.HasComponent<PowerNode>(entities[i]) || em.GetComponentData<Building>(entities[i]).faction != faction)
                continue;
            PowerNode node = em.GetComponentData<PowerNode>(entities[i]);
            grid.Add(new GridNode
            {
                position = em.GetComponentData<LocalTransform>(entities[i]).Position,
                range = node.range,
                connected = node.connected
            });
        }
        entities.Dispose();
    }

    private void EnsureStyles()
    {
        if (titleStyle != null)
            return;
        titleStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 13, fontStyle = FontStyle.Bold };
        titleStyle.normal.textColor = Color.white;
        smallStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 10 };
        smallStyle.normal.textColor = new Color(0.8f, 0.8f, 0.8f, 0.9f);
        tipStyle = new GUIStyle(GUI.skin.label) { fontSize = 12 };
    }

    private void OnDisable()
    {
        GameInput.BuildMenuBusy = false;
    }
}
