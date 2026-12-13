using System.IO;
using UnityEditor;
using UnityEngine;

// Tools > Spacey > Build Grix Prefabs / Build Postibule Prefabs / Build All Faction Prefabs
//
// For each faction model (FBX from the Blender scripts in ArtSource/): points it at the URP materials, then
// saves a prefab. Each prefab is an empty root (rotation always zero; the game moves and turns it) with the
// model as a child named "Model". The child stays linked to the FBX, so re-exporting from Blender updates it;
// if a model ever faces the wrong way, rotate the child.
//
// Materials: matched by name, first in the model's own Materials folder (Grix_*, Post_*), then in the shared
// Assets/Models/Materials (TeamColour, used by every faction so one player colour tints them all).
//
// Existing prefabs are kept (your edits survive), except an older prefab at the same path that was not made
// from the matching model (e.g. the first placeholder factories): that one is rebuilt in place, keeping its
// asset ID so scene references (Build Catalog) still work.
// Ships also get the gameplay components from Assets/Prefabs/Ships/PlayerStartShip.prefab, same settings.
public static class FactionPrefabBuilder
{
    private const string SharedMaterials = "Assets/Models/Materials";
    public const string TeamColourPath = SharedMaterials + "/TeamColour.mat";
    private const string OldTeamColourPath = "Assets/Models/Grix/Materials/TeamColour.mat";
    private const string ShipTemplate = "Assets/Prefabs/Ships/PlayerStartShip.prefab";

    private struct Item
    {
        public string model, prefab;
        public bool ship, bot, mech, lamp, power;
        public Item(string model, string prefab, bool ship = false, bool bot = false, bool mech = false, bool lamp = false, bool power = false)
        { this.model = model; this.prefab = prefab; this.ship = ship; this.bot = bot; this.mech = mech; this.lamp = lamp; this.power = power; }
    }

    // Engine flames on bots: small, and full size at bot cruising speed.
    private const float BotEngineSize = 1f;
    private const float BotThrusterSize = 0.5f;
    private const float BotFullThrustSpeed = 14f;

    private static readonly Item[] GrixItems =
    {
        new Item("Grix_Rudar.fbx", "Rudar - Mining Bot.prefab", bot: true),
        new Item("Grix_Prijevoznik.fbx", "Prijevoznik - Transport.prefab", bot: true),
        new Item("Grix_Skladiste.fbx", "Skladiste - Storage Depot.prefab"),
        new Item("Grix_VilinKonjic.fbx", "Vilin Konjic - Player Ship.prefab", ship: true),
        new Item("Grix_Tvornica.fbx", "Tvornica - Worker Factory.prefab"),
        new Item("Grix_Rafinerija.fbx", "Rafinerija - Refinery.prefab"),
    };

    private static readonly Item[] PostibuleItems =
    {
        new Item("Post_Gravare.fbx", "Gravare - Mining Bot.prefab", bot: true),
        new Item("Post_Robotkammare.fbx", "Robotkammare - Worker Factory.prefab"),
        new Item("Post_Forrad.fbx", "Forrad - Storage Depot.prefab"),
        new Item("Post_Rela.fbx", "Rela - Relay Pylon.prefab", lamp: true, power: true),
        new Item("Post_Kraftverk.fbx", "Kraftverk - Power Generator.prefab", mech: true, power: true),
        new Item("Post_Raffinaderi.fbx", "Raffinaderi - Refinery.prefab"),
        new Item("Post_Svala.fbx", "Svala - Player Ship.prefab", ship: true),
    };

    // Fernmark (German): moving parts and blinking lights on every model.
    private static readonly Item[] FernmarkItems =
    {
        new Item("Fern_Schurfer.fbx", "Schurfer - Mining Bot.prefab", bot: true, mech: true),
        new Item("Fern_Roboterstube.fbx", "Roboterstube - Worker Factory.prefab", mech: true),
        new Item("Fern_Lager.fbx", "Lager - Storage Depot.prefab", mech: true),
        new Item("Fern_Raffinerie.fbx", "Raffinerie - Refinery.prefab", mech: true),
        new Item("Fern_Sperber.fbx", "Sperber - Player Ship.prefab", ship: true, mech: true),
        new Item("Fern_Kraftwerk.fbx", "Kraftwerk - Power Generator.prefab", mech: true, power: true),
        new Item("Fern_Strommast.fbx", "Strommast - Relay.prefab", lamp: true, power: true),
    };

    [MenuItem("Tools/Spacey/Build Fernmark Prefabs")]
    public static void BuildFernmark() => Build("Fernmark", "Assets/Models/Fernmark/", "Assets/Prefabs/Fernmark/", FernmarkItems);

    [MenuItem("Tools/Spacey/Build Grix Prefabs")]
    public static void BuildGrix() => Build("Grix", "Assets/Models/Grix/", "Assets/Prefabs/Grix/", GrixItems);

    [MenuItem("Tools/Spacey/Build Postibule Prefabs")]
    public static void BuildPostibule() => Build("Postibule", "Assets/Models/Postibule/", "Assets/Prefabs/Postibule Sanctuary/", PostibuleItems);

    [MenuItem("Tools/Spacey/Build All Faction Prefabs")]
    public static void BuildAll()
    {
        BuildGrix();
        BuildPostibule();
        BuildFernmark();
    }

    private static void Build(string faction, string modelFolder, string prefabFolder, Item[] items)
    {
        EnsureSharedTeamColour();
        Directory.CreateDirectory(prefabFolder);
        int created = 0, kept = 0, replaced = 0, missing = 0;

        foreach (Item item in items)
        {
            string modelPath = modelFolder + item.model;
            string prefabPath = prefabFolder + item.prefab;

            ModelImporter importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogWarning(faction + " prefabs: model not found at " + modelPath);
                missing++;
                continue;
            }

            // Like the Materials tab's Search and Remap, by material name: the model's own Materials folder
            // first, then parent folders' Materials (Assets/Models/Materials holds the shared TeamColour).
            importer.bakeAxisConversion = false; // the export already puts the models in Unity's axes
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            importer.SearchAndRemapMaterials(ModelImporterMaterialName.BasedOnMaterialName, ModelImporterMaterialSearch.RecursiveUp);
            importer.SaveAndReimport();

            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (existing != null && BuiltFromModel(existing, modelPath))
            {
                if (item.bot)
                    EnsureBotPropulsion(prefabPath);
                if (item.mech)
                    EnsureMechanicalParts(prefabPath);
                if (item.lamp)
                    EnsurePowerLamp(prefabPath);
                if (item.power)
                    EnsureComponent<PowerAnchor_Authoring>(prefabPath);
                kept++;
                continue;
            }
            if (existing != null)
                replaced++;

            GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            GameObject root = new GameObject(Path.GetFileNameWithoutExtension(prefabPath));
            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, root.transform);
            model.name = "Model";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;
            if (item.ship)
                CopyShipComponents(root, faction);
            if (item.bot)
                AddBotPropulsion(root);
            if (item.mech)
                root.AddComponent<MechanicalParts_Authoring>();
            if (item.lamp)
                root.AddComponent<PowerLamp_Authoring>();
            if (item.power)
                root.AddComponent<PowerAnchor_Authoring>();
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath); // overwriting keeps the asset ID
            Object.DestroyImmediate(root);
            created++;
        }

        AssetDatabase.SaveAssets();
        Debug.Log(faction + " prefabs: " + created + " built (" + replaced + " of them replaced an older prefab), " + kept +
                  " already existed" + (missing > 0 ? ", " + missing + " models missing" : "") +
                  " (materials remapped on all). Folder: " + prefabFolder);
    }

    // One TeamColour material for every faction, in Assets/Models/Materials. The first run moves the Grix one
    // there (same asset ID, so existing models and prefabs keep pointing at it).
    private static void EnsureSharedTeamColour()
    {
        if (AssetDatabase.LoadAssetAtPath<Material>(TeamColourPath) != null)
            return;
        if (!AssetDatabase.IsValidFolder(SharedMaterials))
            AssetDatabase.CreateFolder("Assets/Models", "Materials");
        if (AssetDatabase.LoadAssetAtPath<Material>(OldTeamColourPath) != null)
        {
            string error = AssetDatabase.MoveAsset(OldTeamColourPath, TeamColourPath);
            if (string.IsNullOrEmpty(error))
                Debug.Log("Faction prefabs: moved TeamColour.mat to " + TeamColourPath + " so every faction shares it.");
            else
                Debug.LogWarning("Faction prefabs: couldn't move TeamColour.mat (" + error + ").");
        }
        else
        {
            Debug.LogWarning("Faction prefabs: no TeamColour.mat found; player-colour parts will use their FBX material.");
        }
    }

    // True if the prefab's "Model" child is an instance of this model (i.e. this tool made it from it).
    private static bool BuiltFromModel(GameObject prefab, string modelPath)
    {
        Transform model = prefab.transform.Find("Model");
        if (model == null)
            return false;
        Object source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(model.gameObject);
        return source != null && AssetDatabase.GetAssetPath(source) == modelPath;
    }

    // Adds bot-sized engine flames to an existing bot prefab, unless it already has Propulsion (keeps your settings).
    private static void EnsureBotPropulsion(string prefabPath)
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
        if (contents.GetComponent<Propulsion_Authoring>() == null)
        {
            RemoveStrayPropulsionSets(contents);
            AddBotPropulsion(contents);
            PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
            Debug.Log("Faction prefabs: added engine flames to " + prefabPath);
        }
        PrefabUtility.UnloadPrefabContents(contents);
    }

    // Adds the moving-parts animator to an existing prefab that doesn't have it yet.
    private static void EnsureMechanicalParts(string prefabPath)
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
        if (contents.GetComponent<MechanicalParts_Authoring>() == null)
        {
            contents.AddComponent<MechanicalParts_Authoring>();
            PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
        }
        PrefabUtility.UnloadPrefabContents(contents);
    }

    private static void EnsureComponent<T>(string prefabPath) where T : Component
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
        if (contents.GetComponent<T>() == null)
        {
            contents.AddComponent<T>();
            PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
        }
        PrefabUtility.UnloadPrefabContents(contents);
    }

    private static void EnsurePowerLamp(string prefabPath)
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
        if (contents.GetComponent<PowerLamp_Authoring>() == null)
        {
            contents.AddComponent<PowerLamp_Authoring>();
            PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
        }
        PrefabUtility.UnloadPrefabContents(contents);
    }

    // The flames use the Engines/Thrusters sockets that come with the model.
    private static void AddBotPropulsion(GameObject root)
    {
        Propulsion_Authoring p = root.AddComponent<Propulsion_Authoring>();
        p.engineSize = BotEngineSize;
        p.thrusterSize = BotThrusterSize;
        p.fullThrustSpeed = BotFullThrustSpeed;
        p.boostStyle = 0; // bots don't boost
    }

    // A hand-added generic "PropulsionSetup" child has sockets for another ship and would add stray flames.
    private static void RemoveStrayPropulsionSets(GameObject root)
    {
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            if (child != null && child != root.transform && child.name.StartsWith("PropulsionSetup"))
            {
                Debug.Log("Faction prefabs: removed " + child.name + " from " + root.name + " (the model brings its own engine sockets).");
                Object.DestroyImmediate(child.gameObject);
            }
        }
    }

    // Copies every script on the template ship's root (controller, propulsion, targetable...) with its settings.
    private static void CopyShipComponents(GameObject target, string faction)
    {
        GameObject template = AssetDatabase.LoadAssetAtPath<GameObject>(ShipTemplate);
        if (template == null)
        {
            Debug.LogWarning(faction + " prefabs: " + ShipTemplate + " not found; add the ship components by hand.");
            return;
        }
        foreach (MonoBehaviour source in template.GetComponents<MonoBehaviour>())
        {
            if (source == null)
                continue;
            Component copy = target.GetComponent(source.GetType());
            if (copy == null)
                copy = target.AddComponent(source.GetType());
            EditorUtility.CopySerialized(source, copy);
        }
    }
}
