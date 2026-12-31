using UnityEditor;
using UnityEngine;

// Tools > Spacey > Game Setup: every game setting in one window, without opening the subscene.
//   Top:            player faction and Free Build, always in view
//   Game tab:       the Game Setup asset (start, asteroid field, mining, ships, pirates, engine flames)
//   Build Catalog:  costs, build times, faction tuning, repair rules, prefabs
// Changes are saved to the assets before Play, so the subscene re-bakes with them.
public class GameSetupWindow : EditorWindow
{
    private static readonly string[] Tabs = { "Game", "Build Catalog" };

    private int tab;
    private Vector2 scroll;
    private Editor setupEditor, catalogEditor;

    [MenuItem("Tools/Spacey/Game Setup", priority = 0)]
    public static void Open() => GetWindow<GameSetupWindow>("Game Setup");

    private void OnGUI()
    {
        GameSetup setup = AssetDatabase.LoadAssetAtPath<GameSetup>(GameSetup.DefaultPath);
        BuildCatalogSettings catalog = AssetDatabase.LoadAssetAtPath<BuildCatalogSettings>(BuildCatalogSettings.DefaultPath);
        if (setup == null || catalog == null)
        {
            EditorGUILayout.Space(8);
            EditorGUILayout.HelpBox("The settings assets are missing from Assets/Settings.", MessageType.Warning);
            if (GUILayout.Button("Create them with default values"))
            {
                LoadOrCreate<GameSetup>(GameSetup.DefaultPath);
                LoadOrCreate<BuildCatalogSettings>(BuildCatalogSettings.DefaultPath);
            }
            return;
        }

        // Always in view: the two settings changed most often.
        EditorGUILayout.Space(6);
        EditorGUI.BeginChangeCheck();
        var faction = (CombatFaction)EditorGUILayout.EnumPopup(new GUIContent("Player faction", "Which faction you play"), setup.playerFaction);
        bool free = EditorGUILayout.Toggle(new GUIContent("Free Build", "Testing: ignore costs and build instantly"), catalog.freeBuild);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObjects(new Object[] { setup, catalog }, "Game Setup");
            setup.playerFaction = faction;
            catalog.freeBuild = free;
            EditorUtility.SetDirty(setup);
            EditorUtility.SetDirty(catalog);
        }

        EditorGUILayout.Space(6);
        tab = GUILayout.Toolbar(tab, Tabs);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        if (tab == 0)
        {
            Editor.CreateCachedEditor(setup, null, ref setupEditor);
            setupEditor.OnInspectorGUI();
        }
        else
        {
            Editor.CreateCachedEditor(catalog, null, ref catalogEditor);
            catalogEditor.OnInspectorGUI();
        }
        EditorGUILayout.EndScrollView();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Show asset"))
            EditorGUIUtility.PingObject(tab == 0 ? (Object)setup : catalog);
        if (GUILayout.Button("Save now"))
            SaveSettings();
        EditorGUILayout.EndHorizontal();
    }

    private void OnLostFocus() => SaveSettings();
    private void OnDisable() => SaveSettings();

    public static void SaveSettings()
    {
        GameSetup setup = AssetDatabase.LoadAssetAtPath<GameSetup>(GameSetup.DefaultPath);
        BuildCatalogSettings catalog = AssetDatabase.LoadAssetAtPath<BuildCatalogSettings>(BuildCatalogSettings.DefaultPath);
        if (setup != null) AssetDatabase.SaveAssetIfDirty(setup);
        if (catalog != null) AssetDatabase.SaveAssetIfDirty(catalog);
    }

    public static T LoadOrCreate<T>(string path) where T : ScriptableObject
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset != null)
            return asset;
        asset = CreateInstance<T>();
        if (asset is GameSetup setup)
            setup.FillAsteroidPrefabs();
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
        AssetDatabase.CreateAsset(asset, path);
        AssetDatabase.SaveAssets();
        return asset;
    }
}

// Saves the settings assets before Play, so the subscene bakes what you just changed.
[InitializeOnLoad]
static class GameSetupAutoSave
{
    static GameSetupAutoSave()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.ExitingEditMode)
                GameSetupWindow.SaveSettings();
        };
    }
}
