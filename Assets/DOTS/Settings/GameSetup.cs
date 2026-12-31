using UnityEngine;

// The game's setup: who the player is and where they start, the asteroid field, mining, and the libraries
// of ships, pirates and engine flames. An asset (Assets/Settings/GameSetup.asset), edited in
// Tools > Spacey > Game Setup; the subscene's GameSetup_Authoring bakes it, and re-bakes whenever it changes.
[CreateAssetMenu(menuName = "Spacey/Game Setup", fileName = "GameSetup")]
public class GameSetup : ScriptableObject
{
    public const string DefaultPath = "Assets/Settings/GameSetup.asset";

    [Header("Player start")]
    public CombatFaction playerFaction = CombatFaction.PostibuleSanctuary;
    [Tooltip("Which starter hex to use; different numbers give different hexes")]
    public int playerStartSlot = 0;

    [Header("Session")]
    [Tooltip("Same seed = same field everywhere. Will come from the server later.")]
    public uint seed = 20261024;

    [Header("Map")]
    public float mapRadius = 10000f;
    [Tooltip("Hex radius, centre to corner")]
    public float hexSize = 200f;

    [Header("Homeworlds (x, z)")]
    public Vector2 grixHome = new Vector2(4500f, -6200f);
    public Vector2 postibuleHome = new Vector2(-7400f, 900f);
    [UnityEngine.Serialization.FormerlySerializedAs("fairwayHome")] public Vector2 fernmarkHome = new Vector2(5400f, 5400f);
    public float newbieZoneRadius = 1800f;
    [Tooltip("Hexes between the newbie zone and this distance are player start hexes")]
    public float starterRingRadius = 4000f;

    [Header("Asteroids")]
    [Tooltip("Filled from Assets/Models/LowPolyAsteroids/Prefabs when the component is added")]
    public GameObject[] asteroidPrefabs;
    public int starterAsteroidsPerHex = 6;
    [Tooltip("x at the map edge, y at the centre")]
    public Vector2Int wildAsteroidsPerHex = new Vector2Int(2, 6);
    [Tooltip("Asteroid radius in world units")]
    public Vector2 radiusRange = new Vector2(1.5f, 6f);
    [Tooltip("Slow tumble, degrees per second")]
    public Vector2 spinDegreesPerSecond = new Vector2(2f, 8f);

    [Header("Mining")]
    [Tooltip("Chance per hit that a piece of ore pops out")]
    [Range(0f, 1f)] public float oreDropChance = 0.5f;
    [Tooltip("Ore pieces each asteroid gives before it breaks up")]
    public int orePerAsteroid = 100;
    [Tooltip("How far ore pops out beyond the asteroid's surface: x = min, y = max")]
    public Vector2 oreScatterDistance = new Vector2(1f, 2f);
    [Tooltip("Seconds for ore to pop out to its resting spot")]
    public float oreScatterTime = 0.4f;
    [Tooltip("How far from the direction of the shot ore may fly, in degrees")]
    public float oreSpreadDegrees = 70f;
    [Tooltip("One prefab per ore type, in order: Iron, Copper, Silicate, Ice, Carbon, Gold, Fermite. " +
             "Empty slots fall back to Assets/Prefabs/Ore/Ore_<Type>.prefab")]
    public GameObject[] orePrefabs = new GameObject[AsteroidFieldRules.ResourceCount];

    [Header("Layers")]
    [Tooltip("Which layers hit and target each other. Empty = " + LayerMatrixSettings.DefaultPath + " (Tools > Spacey > Layer Matrix)")]
    public LayerMatrixSettings layerMatrix;

    [Header("Libraries")]
    [Tooltip("Ship prefabs the game can spawn. GameSession's Starting Ship Type picks one by its position in this list (0 = first).")]
    public GameObject[] shipTypes = new GameObject[0];

    [Tooltip("Which pirate parties appear and when. Empty = " + PirateRoster.DefaultPath + " (Tools > Spacey > Pirate Roster)")]
    public PirateRoster pirateRoster;

    [Tooltip("Empty = " + EngineEffectLibrary.DefaultPath + " (Tools > Spacey > Engine Effect Library)")]
    public EngineEffectLibrary engineEffects;

#if UNITY_EDITOR
    private void Reset() => FillAsteroidPrefabs();

    public void FillAsteroidPrefabs()
    {
        string[] guids = UnityEditor.AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Models/LowPolyAsteroids/Prefabs" });
        var list = new System.Collections.Generic.List<GameObject>();
        foreach (string guid in guids)
        {
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
            GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab != null)
                list.Add(prefab);
        }
        asteroidPrefabs = list.ToArray();
    }
#endif
}
