#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public partial class L2InterludeTileBatchWindow : EditorWindow
{
    string _allowlist = "16_24,16_25,17_24,17_25";
    string _denylist = string.Empty;
    string _clientRoot = string.Empty;
    string _umodelExport = string.Empty;
    string _umodelSoundExport = string.Empty;
    string _umodelSoundUnityExport = string.Empty;
    bool _includeGlobalMaterials = true;
    bool _refreshManifestAfterRun = true;
    L2InterludeBakeStep _steps = L2InterludeTileBakePipeline.DefaultSteps | L2InterludeBakeStep.GenerateMaterials;
    Vector2 _scroll;
    List<L2InterludeTileBakeResult> _lastResults = new List<L2InterludeTileBakeResult>();

    [MenuItem("Fineage/Login/Rebuild l2_lobby terrain mesh")]
    public static void RebuildLobbyTerrain()
    {
        RebuildLobbyScene(
            L2InterludeBakeStep.GenerateTerrain | L2InterludeBakeStep.ConvertTerrainToMesh
            | L2InterludeBakeStep.GenerateDecoLayerMesh,
            placeTerrain: true, placeStatic: false, placeBrushes: false, placeSky: false);
    }

    /// <summary>
    /// Replace the additive login scene roots from the baked map prefabs.
    /// Prior RebuildLobby* menu items left l2_lobby(Clone) copies in the scene;
    /// overlapping terrain meshes z-fight and wash the path to fog-white.
    /// </summary>
    public static bool RebuildLobbyScene(
        L2InterludeBakeStep bakeSteps,
        bool placeTerrain,
        bool placeStatic,
        bool placeBrushes,
        bool placeSky)
    {
        const string scenePath = "Assets/Resources/Scenes/l2_lobby.unity";
        const string mapRoot = "Assets/Resources/Data/Maps/l2_lobby/";
        if (bakeSteps != L2InterludeBakeStep.None)
        {
            L2InterludeTileBakeResult result = L2InterludeTileBakePipeline.RunSingleTile("l2_lobby", bakeSteps);
            if (result == null || !result.success)
            {
                Debug.LogError("[LoginLobby] bake failed; scene not replaced");
                return false;
            }
        }

        var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(
            scenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);
        GameObject terrainPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(mapRoot + "l2_lobby.prefab");
        GameObject staticPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(mapRoot + "StaticMeshes.prefab");
        GameObject brushesPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(mapRoot + "Brushes.prefab");
        GameObject skyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(mapRoot + "SkyBackdrop.prefab");

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root == null)
                continue;
            GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(root);
            bool terrainRoot = IsLobbyTerrainRoot(root, source, terrainPrefab);
            bool staticRoot = source == staticPrefab || root.name == "StaticMeshes";
            bool brushesRoot = source == brushesPrefab || root.name == "Brushes";
            bool skyRoot = source == skyPrefab || root.name == "L2SkyBackdrop" || root.name == "SkyBackdrop";
            if ((placeTerrain && terrainRoot) || (placeStatic && staticRoot)
                || (placeBrushes && brushesRoot) || (placeSky && skyRoot))
                UnityEngine.Object.DestroyImmediate(root);
        }

        if (placeTerrain)
        {
            if (terrainPrefab == null)
            {
                Debug.LogError("[LoginLobby] l2_lobby.prefab missing");
                return false;
            }
            PrefabUtility.InstantiatePrefab(terrainPrefab, scene);
        }
        if (placeStatic)
        {
            if (staticPrefab == null)
            {
                Debug.LogError("[LoginLobby] StaticMeshes.prefab missing");
                return false;
            }
            PrefabUtility.InstantiatePrefab(staticPrefab, scene);
        }
        if (placeBrushes)
        {
            if (brushesPrefab == null)
            {
                Debug.LogError("[LoginLobby] Brushes.prefab missing");
                return false;
            }
            PrefabUtility.InstantiatePrefab(brushesPrefab, scene);
        }
        if (placeSky)
        {
            if (skyPrefab == null)
            {
                Debug.LogError("[LoginLobby] SkyBackdrop.prefab missing");
                return false;
            }
            PrefabUtility.InstantiatePrefab(skyPrefab, scene);
        }

        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene, scenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("[LoginLobby] scene roots replaced (terrain=" + placeTerrain
            + " static=" + placeStatic + " brushes=" + placeBrushes + " sky=" + placeSky + ")");
        return true;
    }

    static bool IsLobbyTerrainRoot(GameObject root, GameObject source, GameObject terrainPrefab)
    {
        if (terrainPrefab != null && source == terrainPrefab)
            return true;
        string n = root.name;
        if (n != "l2_lobby" && n != "l2_lobby(Clone)" && !n.StartsWith("l2_lobby(", System.StringComparison.Ordinal))
            return false;
        return root.GetComponent<MeshRenderer>() != null || root.GetComponent<Terrain>() != null;
    }

    [MenuItem("Fineage/Login/Rebuild l2_lobby sky only")]
    public static void RebuildLobbySky()
    {
        RebuildLobbyScene(
            L2InterludeBakeStep.BuildSkyBackdrop,
            placeTerrain: false, placeStatic: false, placeBrushes: false, placeSky: true);
    }

    [MenuItem("Fineage/Login/Rebuild l2_lobby BSP (sky fix)")]
    public static void RebuildLobbyBrushes()
    {
        RebuildLobbyScene(
            L2InterludeBakeStep.BuildBrushes | L2InterludeBakeStep.BuildSkyBackdrop,
            placeTerrain: false, placeStatic: false, placeBrushes: true, placeSky: true);
    }








}
#endif
