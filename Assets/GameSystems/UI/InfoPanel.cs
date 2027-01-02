using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

// The info panel: what the selected unit or building is and what it is doing. Bottom-left, above the
// weapon bar. One layout for everyone, drawn in the player's faction skin:
//   Postibule  "Faktaruta"   white enamel, sanctuary blue, gold hairline, mint glow
//   Fernmark   "Datenblatt"  dark iron, double brass frame, parchment text (steampunk)
//   Grix       "Podaci"      plum chitin, orchid glow, red-white-blue band, bars made of cells
// Value colours are the same in every skin: health light green, cargo tan, power yellow, level orchid,
// repair and warnings orange. Each faction also has its own words (Hull, Hopper, Brood, Mutations...).
// Several selected: one short row per unit (name, health, cargo).
public static class InfoPanel
{
    private const float Width = 300f;
    private const float Pad = 12f;
    private const int MaxRows = 8;
    private static readonly string[] ResourceNames = { "Iron", "Copper", "Silicate", "Ice", "Carbon", "Gold", "Fermite" };

    private static readonly Color HealthColour = Hex(0xCCE8CC);
    private static readonly Color CargoColour = Hex(0xD8B98A);
    private static readonly Color PowerColour = Hex(0xF2C94C);
    private static readonly Color LevelColour = Hex(0xCC8CC8);
    private static readonly Color LevelInk = Hex(0x671351);
    private static readonly Color WarnColour = Hex(0xE17633);
    private static readonly Color GoodDot = Hex(0x4CC26A);

    private class Skin
    {
        public string title;
        public Color background, border, glow, text, muted, track, accent, warnText;
        public float radius;
        public bool doubleFrame, cells, tricolour;
        public string health, buildingHealth, cargo, energy, upgrades, queue;
    }

    private static readonly Skin Postibule = new Skin
    {
        title = "Faktaruta", background = Hex(0xF6EFEE), border = Hex(0xE8B931), glow = new Color(0.62f, 0.94f, 0.78f, 0.35f),
        text = Hex(0x1E2A44), muted = Hex(0x4A5670), track = Hex(0x1E2A44), accent = Hex(0x2454A0), warnText = Hex(0x8A3D0F),
        radius = 14f, health = "Health", buildingHealth = "Health", cargo = "Cargo", energy = "Power", upgrades = "Upgrades", queue = "Build queue"
    };

    private static readonly Skin Fernmark = new Skin
    {
        title = "Datenblatt", background = Hex(0x221A14), border = Hex(0xB8893A), glow = new Color(0f, 0f, 0f, 0f),
        text = Hex(0xF1E4C8), muted = Hex(0xC9B68F), track = Hex(0x0E0A07), accent = Hex(0xE8C27A), warnText = Hex(0xF0A472),
        radius = 4f, doubleFrame = true,
        health = "Hull", buildingHealth = "Structure", cargo = "Hopper", energy = "Steam power", upgrades = "Fittings", queue = "Work orders"
    };

    private static readonly Skin Grix = new Skin
    {
        title = "Podaci", background = Hex(0x1B0B18), border = Hex(0x5A1F4A), glow = new Color(0.8f, 0.55f, 0.78f, 0.28f),
        text = Hex(0xF3E6F0), muted = Hex(0xC9A9C2), track = Hex(0x3A1A33), accent = Hex(0xCC8CC8), warnText = Hex(0xF0A472),
        radius = 12f, cells = true, tricolour = true,
        health = "Vitality", buildingHealth = "Vitality", cargo = "Cargo", energy = "Energy", upgrades = "Mutations", queue = "Brood"
    };

    private static Skin skin;
    private static bool drawing;
    private static float x, y, w;
    private static GUIStyle titleStyle, textStyle, smallStyle, badgeStyle, buttonStyle;
    private static UnitId? selectAllRequest;

    // Draws the panel for the selection (nothing when it's empty) and returns where it is (empty Rect when
    // nothing drew). selectAll: the player asked to select every unit of this kind.
    public static Rect Draw(EntityManager em, List<Entity> selected, out UnitId? selectAll)
    {
        selectAll = null;
        var live = new List<Entity>();
        foreach (Entity e in selected)
            if (em.Exists(e) && (em.HasComponent<WorkerBot>(e) || em.HasComponent<Building>(e)))
                live.Add(e);
        if (live.Count == 0)
            return Rect.zero;

        EnsureStyles();
        CombatFaction faction = GameEcs.PlayerFaction;
        skin = faction == CombatFaction.Fernmark ? Fernmark : faction == CombatFaction.Grix ? Grix : Postibule;

        // Measure, then draw the frame, then draw the content in it.
        drawing = false;
        float height = Content(em, live, faction, 0f, 0f);
        const float weaponBar = 16f + 34f + 10f;
        var panel = new Rect(16f, Screen.height - weaponBar - height, Width, height);
        GameInput.RegisterUiRect(panel);
        DrawFrame(panel);
        drawing = true;
        selectAllRequest = null;
        Content(em, live, faction, panel.x, panel.y);
        selectAll = selectAllRequest;
        return panel;
    }

    private static float Content(EntityManager em, List<Entity> live, CombatFaction faction, float left, float top)
    {
        x = left + Pad;
        y = top + Pad + (skin.tricolour ? 6f : 0f);
        w = Width - Pad * 2f;
        Caption(skin.title);
        if (live.Count > 1)
            Many(em, live, faction);
        else if (em.HasComponent<Building>(live[0]))
            OneBuilding(em, live[0], faction);
        else
            OneUnit(em, live[0], faction);
        return y + Pad - top;
    }

    // ---------------------------------------------------------------- one unit

    private static void OneUnit(EntityManager em, Entity e, CombatFaction faction)
    {
        WorkerBot bot = em.GetComponentData<WorkerBot>(e);
        bool gatherer = em.HasComponent<Gatherer>(e);
        UnitId unit = gatherer ? UnitId.Gatherer : UnitId.WorkerBot;
        string name = FactionNames.Name(unit, faction);
        Header($"{name}  #{bot.number}", FactionNames.English(unit), 1);

        if (em.HasComponent<Health>(e))
        {
            Health h = em.GetComponentData<Health>(e);
            Bar(skin.health, h.Fraction, HealthColour, $"{h.current:0} / {h.max:0}");
        }

        float total = 0f;
        var parts = new System.Text.StringBuilder();
        if (em.HasBuffer<CargoItem>(e))
        {
            DynamicBuffer<CargoItem> cargo = em.GetBuffer<CargoItem>(e, true);
            for (int i = 0; i < cargo.Length && i < ResourceNames.Length; i++)
            {
                total += cargo[i].amount;
                if (cargo[i].amount >= 0.5f)
                    parts.Append(parts.Length > 0 ? "  ·  " : "").Append(ResourceNames[i]).Append(' ').Append(cargo[i].amount.ToString("0"));
            }
        }
        float capacity = em.HasComponent<OreCollector>(e) ? em.GetComponentData<OreCollector>(e).capacity : 0f;
        if (capacity > 0f)
        {
            Bar(skin.cargo, total / capacity, CargoColour, total >= capacity - 0.01f ? $"{total:0} / {capacity:0} · full" : $"{total:0} / {capacity:0}");
            if (parts.Length > 0)
                Text(parts.ToString(), smallStyle, skin.muted, 2f);
        }

        string state;
        Color dot = GoodDot;
        if (gatherer)
        {
            Gatherer g = em.GetComponentData<Gatherer>(e);
            state = g.hauling ? "Hauling to storage" : g.hasPost ? "Waiting by the miners to take their ore" : "Looking for miners";
        }
        else
        {
            switch (bot.state)
            {
                case BotState.Mining: state = "Mining"; break;
                case BotState.Returning: state = "Returning with ore"; break;
                case BotState.Moving: state = "Moving"; break;
                default: state = "Idle: right-click an asteroid to mine it"; dot = WarnColour; break;
            }
        }
        StateLine(state, dot);
        Upgrades();

        if (Button($"Select all {name}"))
            selectAllRequest = unit;
    }

    // ---------------------------------------------------------------- one building

    private static void OneBuilding(EntityManager em, Entity e, CombatFaction faction)
    {
        Building b = em.GetComponentData<Building>(e);
        Header(FactionNames.Name(b.id, b.faction), FactionNames.English(b.id), 1);
        GameEcs.TryGetCatalog(out BuildCatalog catalog);

        if (!b.IsComplete)
        {
            float pct = b.progress / math.max(0.01f, b.buildTime);
            Bar("Construction", pct, skin.accent, $"{pct * 100f:0}% · {Clock(b.buildTime - b.progress)} left");
            return;
        }

        if (em.HasComponent<Health>(e))
        {
            Health h = em.GetComponentData<Health>(e);
            Bar(skin.buildingHealth, h.Fraction, HealthColour, $"{h.current:0} / {h.max:0}");
            if (em.HasComponent<Repair>(e) && h.current < h.max - 0.01f)
                RepairLine(em.GetComponentData<Repair>(e), h, b.faction);
        }

        // Power.
        if (em.HasComponent<PowerNode>(e))
        {
            PowerNode node = em.GetComponentData<PowerNode>(e);
            string detail = b.id == BuildingId.Generator
                ? $"Supplies {catalog.GeneratorOutput(GameEcs.Tuning(b.faction)):0} · grid load {node.gridDemand:0} / {node.gridSupply:0}"
                : node.connected ? $"Carries power · grid load {node.gridDemand:0} / {node.gridSupply:0}" : "Out of reach of the grid";
            StateLine(detail, node.connected ? PowerColour : WarnColour);
        }
        else if (em.HasComponent<Powered>(e))
        {
            Powered p = em.GetComponentData<Powered>(e);
            float repairDraw = em.HasComponent<Repair>(e) ? em.GetComponentData<Repair>(e).wantsPower : 0f;
            string draw = p.draw > 0f ? $" · draws {p.draw:0}" : "";
            if (repairDraw > 0f) draw += $" (+{repairDraw:0} repairing)";
            string text = p.value
                ? $"On the grid{draw} · load {p.gridDemand:0} / {p.gridSupply:0}"
                : p.gridSupply > 0f ? $"Not enough power{draw} · load {p.gridDemand:0} / {p.gridSupply:0}" : "No power: build a power pole or generator nearby";
            StateLine(text, p.value ? GoodDot : WarnColour);
        }
        else if (b.faction == CombatFaction.Grix)
            StateLine("Self-powered: no grid needed", GoodDot);

        // Defence.
        if (em.HasComponent<Turret>(e))
        {
            Turret t = em.GetComponentData<Turret>(e);
            Text($"Range {t.range:0} · {t.damage:0} damage every {t.interval:0.#} s", textStyle, skin.text, 4f);
        }

        // Training queue.
        if (em.HasBuffer<QueuedUnit>(e) && em.HasComponent<TrainQueue>(e))
        {
            DynamicBuffer<QueuedUnit> queue = em.GetBuffer<QueuedUnit>(e, true);
            TrainQueue tq = em.GetComponentData<TrainQueue>(e);
            Caption(skin.queue);
            if (queue.Length == 0)
                Text("Empty: queue units in the panel below", smallStyle, skin.muted, 0f);
            else
            {
                UnitId first = queue[0].unit;
                float time = math.max(0.01f, catalog.UnitTime(first, GameEcs.Tuning(b.faction)));
                float frac = math.saturate(tq.progress / time);
                Bar(FactionNames.Name(first, b.faction), frac, skin.accent,
                    tq.stalled ? "waiting for resources" : $"{frac * 100f:0}% · {Clock(time - tq.progress)}");
                if (queue.Length > 1)
                {
                    var next = new System.Text.StringBuilder("Then: ");
                    for (int i = 1; i < queue.Length; i++)
                        next.Append(i > 1 ? ", " : "").Append(FactionNames.Name(queue[i].unit, b.faction));
                    Text(next.ToString(), smallStyle, skin.muted, 2f);
                }
            }
        }

        Upgrades();
    }

    private static void RepairLine(Repair r, Health h, CombatFaction faction)
    {
        if (!GameEcs.TryGetRepair(faction, out RepairRule rule, out RepairProgress progress))
            return;
        string verb = rule.method == RepairMethod.Regrow ? "Regrowing" : rule.method == RepairMethod.Crew ? "Repair crew at work" : "Restoring";
        string line;
        switch (r.state)
        {
            case RepairState.Waiting: line = $"{verb} starts in {math.ceil(r.waitLeft):0} s"; break;
            case RepairState.Repairing:
                line = $"{verb} · {h.Fraction * 100f:0}% · {Clock((h.max - h.current) / math.max(0.01f, r.rate))} to full"; break;
            case RepairState.NoResources: line = $"Repair crew waiting for resources ({GameEcs.CostText(rule.costPer100)} per 100)"; break;
            case RepairState.NoPower: line = $"Restoring paused: the grid has no {rule.powerDraw:0} power to spare"; break;
            default: return;
        }
        Text(line, smallStyle, skin.warnText, 2f, true);
    }

    // ---------------------------------------------------------------- several

    private static void Many(EntityManager em, List<Entity> live, CombatFaction faction)
    {
        Header($"{live.Count} selected", "Health (green) and cargo (tan) of each", 0);
        int shown = math.min(live.Count, MaxRows);
        for (int i = 0; i < shown; i++)
        {
            Entity e = live[i];
            string name;
            float cargo = -1f;
            if (em.HasComponent<Building>(e))
                name = FactionNames.Name(em.GetComponentData<Building>(e).id, faction);
            else
            {
                UnitId unit = em.HasComponent<Gatherer>(e) ? UnitId.Gatherer : UnitId.WorkerBot;
                name = $"{FactionNames.Name(unit, faction)} #{em.GetComponentData<WorkerBot>(e).number}";
                if (em.HasBuffer<CargoItem>(e) && em.HasComponent<OreCollector>(e))
                {
                    float cap = em.GetComponentData<OreCollector>(e).capacity, total = 0f;
                    DynamicBuffer<CargoItem> items = em.GetBuffer<CargoItem>(e, true);
                    for (int k = 0; k < items.Length; k++) total += items[k].amount;
                    cargo = cap > 0f ? total / cap : -1f;
                }
            }
            float health = em.HasComponent<Health>(e) ? em.GetComponentData<Health>(e).Fraction : -1f;
            Row(name, health, cargo);
        }
        if (live.Count > shown)
            Text($"+ {live.Count - shown} more", smallStyle, skin.muted, 2f);
    }

    // ---------------------------------------------------------------- pieces

    private static void Header(string name, string role, int level)
    {
        float badge = level > 0 ? 44f : 0f;
        float nameH = titleStyle.CalcHeight(new GUIContent(name), w - badge);
        if (drawing)
        {
            titleStyle.normal.textColor = skin.text;
            GUI.Label(new Rect(x, y, w - badge, nameH), name, titleStyle);
            if (level > 0)
            {
                var r = new Rect(x + w - 40f, y + 1f, 40f, 20f);
                Fill(r, skin == Postibule ? Hex(0xF2DDF1) : LevelInk, 10f);
                Outline(r, LevelColour, 10f);
                badgeStyle.normal.textColor = skin == Postibule ? LevelInk : Hex(0xF6EFEE);
                GUI.Label(r, $"Lv {level}", badgeStyle);
            }
        }
        y += nameH;
        Text(role, smallStyle, skin.muted, 0f);
        y += 6f;
    }

    private static void Caption(string text)
    {
        var s = smallStyle;
        float h = 16f;
        if (drawing)
        {
            FontStyle old = s.fontStyle;
            s.fontStyle = FontStyle.Bold;
            s.normal.textColor = skin.muted;
            GUI.Label(new Rect(x, y, w, h), text.ToUpperInvariant(), s);
            s.fontStyle = old;
        }
        y += h + 2f;
    }

    private static void Text(string text, GUIStyle style, Color colour, float before, bool bold = false)
    {
        y += before;
        FontStyle old = style.fontStyle;
        if (bold) style.fontStyle = FontStyle.Bold;
        float h = style.CalcHeight(new GUIContent(text), w);
        if (drawing)
        {
            style.normal.textColor = colour;
            GUI.Label(new Rect(x, y, w, h), text, style);
        }
        style.fontStyle = old;
        y += h;
    }

    private static void Bar(string label, float fraction, Color colour, string value)
    {
        y += 4f;
        if (drawing)
        {
            textStyle.normal.textColor = skin.text;
            textStyle.fontStyle = FontStyle.Bold;
            textStyle.alignment = TextAnchor.UpperLeft;
            GUI.Label(new Rect(x, y, w, 18f), label, textStyle);
            textStyle.alignment = TextAnchor.UpperRight;
            GUI.Label(new Rect(x, y, w, 18f), value, textStyle);
            textStyle.alignment = TextAnchor.UpperLeft;
            textStyle.fontStyle = FontStyle.Normal;
        }
        y += 18f;
        if (drawing)
            Meter(new Rect(x, y, w, 9f), fraction, colour);
        y += 11f;
    }

    private static void Meter(Rect r, float fraction, Color colour)
    {
        fraction = Mathf.Clamp01(fraction);
        if (skin.cells)
        {
            const int count = 10;
            float gap = 3f, cell = (r.width - gap * (count - 1)) / count;
            int lit = Mathf.CeilToInt(fraction * count - 0.001f);
            for (int i = 0; i < count; i++)
                Fill(new Rect(r.x + i * (cell + gap), r.y - 1f, cell, r.height + 2f), i < lit ? colour : skin.track, 3f);
            return;
        }
        float radius = skin.doubleFrame ? 2f : r.height * 0.5f;
        Fill(r, skin.track, radius);
        if (skin.doubleFrame)
            Outline(r, skin.border, radius);
        if (fraction > 0f)
        {
            var inner = skin.doubleFrame ? new Rect(r.x + 1f, r.y + 1f, (r.width - 2f) * fraction, r.height - 2f) : new Rect(r.x, r.y, r.width * fraction, r.height);
            Fill(inner, colour, radius);
        }
    }

    private static void StateLine(string text, Color dot)
    {
        y += 6f;
        float h = Mathf.Max(30f, textStyle.CalcHeight(new GUIContent(text), w - 30f) + 12f);
        if (drawing)
        {
            var r = new Rect(x, y, w, h);
            Fill(r, skin == Postibule ? Color.white : Color.Lerp(skin.background, skin.text, 0.08f), skin.radius * 0.6f);
            Fill(new Rect(x + 10f, y + h * 0.5f - 4.5f, 9f, 9f), dot, 4.5f);
            textStyle.normal.textColor = skin.text;
            GUI.Label(new Rect(x + 26f, y + 6f, w - 32f, h - 12f), text, textStyle);
        }
        y += h;
    }

    private static void Upgrades()
    {
        y += 8f;
        Caption(skin.upgrades);
        Text("None yet: they arrive with the tech tree", smallStyle, skin.muted, 0f);
    }

    private static void Row(string name, float health, float cargo)
    {
        const float h = 20f, barW = 70f;
        if (drawing)
        {
            textStyle.normal.textColor = skin.text;
            GUI.Label(new Rect(x, y, w - barW * 2f - 12f, h), name, textStyle);
            if (health >= 0f)
                Meter(new Rect(x + w - barW * 2f - 6f, y + 6f, barW, 7f), health, HealthColour);
            if (cargo >= 0f)
                Meter(new Rect(x + w - barW, y + 6f, barW, 7f), cargo, CargoColour);
        }
        y += h;
    }

    private static bool Button(string label)
    {
        y += 10f;
        const float h = 32f;
        bool clicked = false;
        if (drawing)
        {
            var r = new Rect(x, y, w, h);
            bool hover = r.Contains(Event.current.mousePosition);
            Fill(r, hover ? Color.Lerp(skin.accent, Color.white, 0.15f) : skin.accent, skin.radius * 0.6f);
            buttonStyle.normal.textColor = skin == Postibule ? Hex(0xF6EFEE) : skin.background;
            GUI.Label(r, label, buttonStyle);
            Event e = Event.current;
            if (hover && e.type == EventType.MouseDown && e.button == 0)
            {
                clicked = true;
                e.Use();
            }
        }
        y += h;
        return clicked;
    }

    private static void DrawFrame(Rect r)
    {
        if (Event.current.type != EventType.Repaint)
            return;
        if (skin.glow.a > 0f)
            Fill(new Rect(r.x - 4f, r.y - 4f, r.width + 8f, r.height + 8f), skin.glow, skin.radius + 4f);
        Fill(r, skin.background, skin.radius);
        Outline(r, skin.border, skin.radius);
        if (skin.doubleFrame)
            Outline(new Rect(r.x + 3f, r.y + 3f, r.width - 6f, r.height - 6f), skin.border, skin.radius);
        if (skin.tricolour)
        {
            float third = (r.width - 2f * skin.radius) / 3f, top = r.y + 4f;
            Fill(new Rect(r.x + skin.radius, top, third, 4f), Hex(0xD7263D), 0f);
            Fill(new Rect(r.x + skin.radius + third, top, third, 4f), Hex(0xF6EFEE), 0f);
            Fill(new Rect(r.x + skin.radius + third * 2f, top, third, 4f), Hex(0x3B5BDB), 0f);
        }
    }

    private static void Fill(Rect r, Color colour, float radius)
    {
        if (Event.current.type == EventType.Repaint)
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, colour, 0f, radius);
    }

    private static void Outline(Rect r, Color colour, float radius)
    {
        if (Event.current.type == EventType.Repaint)
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, colour, 1.5f, radius);
    }

    private static string Clock(float seconds)
    {
        int s = Mathf.Max(0, Mathf.CeilToInt(seconds));
        return $"{s / 60}:{s % 60:00}";
    }

    private static Color Hex(int rgb) => new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);

    private static void EnsureStyles()
    {
        if (titleStyle != null)
            return;
        titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, wordWrap = true };
        textStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true };
        smallStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true };
        badgeStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        buttonStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
    }
}
