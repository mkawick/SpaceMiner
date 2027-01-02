using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using UnityEngine.InputSystem;

// Measures each faction's build curve: when it finishes its first building of each kind, reaches
// 1/5/10/20 miners, gets a gatherer, connects its power grid, and how much ore the player brings in.
// Shows a panel (F6 toggles), logs "[Milestone]" lines to the Console, and on stop writes a CSV to
// <project>/Logs/Milestones/ so runs can be compared and shared. Attaches itself when play starts.
public class MilestoneTimer : MonoBehaviour
{
    public bool showPanel = true;
    [Tooltip("How many of the latest milestones the panel lists (the CSV keeps them all)")]
    public int panelLines = 6;
    [Tooltip("Seconds of ore income averaged for the ore-per-minute figure")]
    public float incomeWindow = 60f;

    private class FactionLog
    {
        public readonly List<(float time, string label)> events = new List<(float, string)>();
        public readonly HashSet<string> done = new HashSet<string>();
        public int miners, gatherers;
    }

    private readonly Dictionary<CombatFaction, FactionLog> logs = new Dictionary<CombatFaction, FactionLog>();
    private readonly Queue<(float time, float total)> income = new Queue<(float, float)>();
    private static readonly int[] MinerSteps = { 1, 5, 10, 20 };
    private static readonly float[] OreSteps = { 100f, 500f, 1000f, 2500f, 5000f };
    private float startTime = -1f, nextScan, lastCargo = -1f, oreBroughtIn;
    private bool freeBuildAtStart;
    private GUIStyle style, header;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AttachOnPlay()
    {
        if (FindAnyObjectByType<MilestoneTimer>() == null)
            new GameObject("Milestone Timer").AddComponent<MilestoneTimer>();
    }

    private float Elapsed => startTime < 0f ? 0f : Time.time - startTime;

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.f6Key.wasPressedThisFrame)
            showPanel = !showPanel;
        if (Time.time < nextScan || !GameEcs.Ready(out EntityManager em))
            return;
        nextScan = Time.time + 0.25f;

        if (startTime < 0f)
        {
            if (!GameEcs.TryGetPlayer(out _, out _))
                return;
            startTime = Time.time;
            freeBuildAtStart = GameEcs.TryGetCatalog(out BuildCatalog c) && c.freeBuild;
        }

        ScanBuildings(em);
        ScanBots(em);
        ScanIncome(em);
    }

    private FactionLog Log(CombatFaction faction)
    {
        if (!logs.TryGetValue(faction, out FactionLog log))
            logs[faction] = log = new FactionLog();
        return log;
    }

    private void Mark(CombatFaction faction, string key, string label)
    {
        FactionLog log = Log(faction);
        if (!log.done.Add(key))
            return;
        log.events.Add((Elapsed, label));
        Debug.Log($"[Milestone] {faction} {Clock(Elapsed)}  {label}");
    }

    private void ScanBuildings(EntityManager em)
    {
        NativeArray<Entity> entities = GameEcs.BuildingQuery.ToEntityArray(Allocator.Temp);
        for (int i = 0; i < entities.Length; i++)
        {
            Building b = em.GetComponentData<Building>(entities[i]);
            if (!b.IsComplete)
                continue;
            Mark(b.faction, "first-" + b.id, $"First {FactionNames.Name(b.id, b.faction)} ({FactionNames.English(b.id)}) complete");
            if (b.id == BuildingId.PowerPole && em.HasComponent<PowerNode>(entities[i]) && em.GetComponentData<PowerNode>(entities[i]).connected)
                Mark(b.faction, "grid", "Power grid: first power pole connected");
        }
        entities.Dispose();
    }

    private void ScanBots(EntityManager em)
    {
        foreach (FactionLog log in logs.Values)
            log.miners = log.gatherers = 0;
        NativeArray<Entity> bots = GameEcs.BotQuery.ToEntityArray(Allocator.Temp);
        for (int i = 0; i < bots.Length; i++)
        {
            CombatFaction f = em.HasComponent<Targetable>(bots[i]) ? em.GetComponentData<Targetable>(bots[i]).faction : CombatFaction.None;
            FactionLog log = Log(f);
            if (em.HasComponent<Gatherer>(bots[i]))
                log.gatherers++;
            else
                log.miners++;
        }
        bots.Dispose();
        foreach (KeyValuePair<CombatFaction, FactionLog> kv in logs)
        {
            foreach (int step in MinerSteps)
                if (kv.Value.miners >= step)
                    Mark(kv.Key, "miners-" + step, step == 1 ? "First miner" : $"{step} miners");
            if (kv.Value.gatherers >= 1)
                Mark(kv.Key, "gatherer", "First gatherer");
        }
    }

    // Ore brought in = every increase in the player's stock (spending lowers it, so only rises count).
    private void ScanIncome(EntityManager em)
    {
        if (!GameEcs.TryGetPlayer(out Entity player, out _) || !em.HasBuffer<CargoItem>(player))
            return;
        DynamicBuffer<CargoItem> cargo = em.GetBuffer<CargoItem>(player, true);
        float total = 0f;
        for (int i = 0; i < cargo.Length; i++)
            total += cargo[i].amount;
        if (lastCargo >= 0f && total > lastCargo)
            oreBroughtIn += total - lastCargo;
        lastCargo = total;

        income.Enqueue((Elapsed, oreBroughtIn));
        while (income.Count > 1 && income.Peek().time < Elapsed - incomeWindow)
            income.Dequeue();

        CombatFaction player0 = GameEcs.PlayerFaction;
        foreach (float step in OreSteps)
            if (oreBroughtIn >= step)
                Mark(player0, "ore-" + step, $"{step:0} ore brought in");
    }

    private float OrePerMinute()
    {
        if (income.Count < 2)
            return 0f;
        (float t0, float a) = income.Peek();
        float span = Mathf.Max(1f, Elapsed - t0);
        return (oreBroughtIn - a) / span * 60f;
    }

    private static string Clock(float seconds) => $"{(int)(seconds / 60f):00}:{(int)(seconds % 60f):00}";

    private void OnGUI()
    {
        if (!showPanel || startTime < 0f || Event.current.type != EventType.Repaint)
            return;
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label) { fontSize = 9, padding = new RectOffset(0, 0, 0, 0) };
            style.normal.textColor = new Color(0.965f, 0.937f, 0.933f, 0.9f);
            header = new GUIStyle(style) { fontStyle = FontStyle.Bold, fontSize = 10 };
        }

        CombatFaction faction = GameEcs.PlayerFaction;
        FactionLog log = Log(faction);
        int first = Mathf.Max(0, log.events.Count - Mathf.Max(0, panelLines));
        int lines = 2 + log.events.Count - first;
        var r = new Rect(16f, 190f, 210f, 8f + lines * 12f);
        GUI.color = new Color(0.03f, 0.04f, 0.06f, 0.75f);
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = Color.white;

        float y = r.y + 4f;
        GUI.Label(new Rect(r.x + 6f, y, r.width, 12f), $"Milestones {Clock(Elapsed)}" + (freeBuildAtStart ? "  FREE BUILD" : "") + "  (F6)", header);
        y += 12f;
        GUI.Label(new Rect(r.x + 6f, y, r.width, 12f), $"Ore/min {OrePerMinute():0} · in {oreBroughtIn:0} · miners {log.miners}", style);
        y += 12f;
        for (int i = first; i < log.events.Count; i++)
        {
            (float time, string label) = log.events[i];
            GUI.Label(new Rect(r.x + 6f, y, r.width - 8f, 12f), $"{Clock(time)} {label}", style);
            y += 12f;
        }
    }

    // Write every faction's milestones to <project>/Logs/Milestones/milestones_<date>.csv when play stops.
    private void OnDestroy()
    {
        if (startTime < 0f || logs.Count == 0)
            return;
        try
        {
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "Milestones"));
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, $"milestones_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
            var sb = new StringBuilder();
            sb.AppendLine($"# player faction {GameEcs.PlayerFaction}, free build {freeBuildAtStart}, run length {Clock(Elapsed)}, ore brought in {oreBroughtIn:0}");
            sb.AppendLine("faction,seconds,clock,milestone");
            foreach (KeyValuePair<CombatFaction, FactionLog> kv in logs)
                foreach ((float time, string label) in kv.Value.events)
                    sb.AppendLine($"{kv.Key},{time:0.0},{Clock(time)},\"{label}\"");
            File.WriteAllText(file, sb.ToString());
            Debug.Log("[Milestone] Saved " + file);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Milestone] Could not save the CSV: " + e.Message);
        }
    }
}
