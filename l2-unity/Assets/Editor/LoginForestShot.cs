using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Editor Play proof for the forest login vista. Armed by
/// /tmp/fineage-login-forest.outpath (not the splash shot path).
/// </summary>
[InitializeOnLoad]
public static class LoginForestShot
{
    const string MenuScenePath = "Assets/Resources/Scenes/Menu.unity";

    static bool _playRequested;
    static bool _exitQueued;
    static bool _diagApplied;
    static double _armedAt;
    static double _playDeadline;
    static string _shotPath;

    static LoginForestShot()
    {
        EditorApplication.update += Poll;
    }

    /// <summary>CLI: Unity -batchmode -projectPath l2-unity -executeMethod LoginForestShot.RunCli</summary>
    public static void RunCli()
    {
        string dest = "/Users/nikitarakitin/Desktop/fineage-login-forest-proof.png";
        string[] args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], "-shotOut", System.StringComparison.OrdinalIgnoreCase))
                dest = args[i + 1];
        }

        Directory.CreateDirectory(Path.GetDirectoryName(dest) ?? "/tmp");
        var worldRenderer = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRendererData>(
            "Assets/Rendering/URP/URP_Renderer.asset");
        if (worldRenderer != null)
        {
            worldRenderer.opaqueLayerMask = worldRenderer.opaqueLayerMask & ~(1 << 24);
            worldRenderer.transparentLayerMask = worldRenderer.transparentLayerMask & ~(1 << 24);
            Debug.Log("[LoginForest] capture excludes L2Sky from ordinary world passes");
        }
        if (System.Array.IndexOf(args, "-withoutYebis") >= 0)
        {
            const string rendererPath = "Assets/Rendering/URP/URP_Renderer.asset";
            var renderer = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.ScriptableRendererData>(rendererPath);
            foreach (var feature in renderer.rendererFeatures)
            {
                if (feature != null && feature.name == "L2FxCompositorRendererFeature")
                {
                    feature.SetActive(false);
                    Debug.Log("[LoginForest] diagnostic capture without D3D9/Yebis compositor");
                }
            }
        }
        if (System.Array.IndexOf(args, "-withoutSkyBackdrop") >= 0
            || System.Array.IndexOf(args, "-withoutAllSky") >= 0)
        {
            const string rendererPath = "Assets/Rendering/URP/URP_Renderer.asset";
            var renderer = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.ScriptableRendererData>(rendererPath);
            foreach (var feature in renderer.rendererFeatures)
            {
                if (feature != null && feature.name == "L2SkyBackdropFeature")
                {
                    feature.SetActive(false);
                    Debug.Log("[LoginForest] diagnostic capture without original SkyZone");
                }
            }
        }
        if (System.Array.IndexOf(args, "-withoutAllSky") >= 0)
        {
            const string rendererPath = "Assets/Rendering/URP/URP_Renderer.asset";
            var renderer = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.ScriptableRendererData>(rendererPath);
            foreach (var feature in renderer.rendererFeatures)
            {
                if (feature != null && feature.name == "L2FxCompositorRendererFeature")
                {
                    feature.SetActive(false);
                    Debug.Log("[LoginForest] diagnostic capture without sky compositor");
                }
            }
        }
        File.WriteAllText(LoginForestPresenter.ShotPathFile, dest);
        Debug.Log("[LoginForest] RunCli armed " + dest);
        // Poll() on update drives play + capture + Exit.
    }

    static void Poll()
    {
        if (_exitQueued)
            return;

        if (string.IsNullOrEmpty(_shotPath))
        {
            if (!File.Exists(LoginForestPresenter.ShotPathFile))
                return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;
            if (EditorUtility.scriptCompilationFailed)
            {
                Debug.LogError("[LoginForest] scripts failed to compile");
                Exit(1);
                return;
            }

            try
            {
                _shotPath = File.ReadAllText(LoginForestPresenter.ShotPathFile).Trim();
            }
            catch (IOException ex)
            {
                Debug.LogError("[LoginForest] could not read shot path: " + ex.Message);
                return;
            }

            if (string.IsNullOrEmpty(_shotPath))
                return;

            _armedAt = EditorApplication.timeSinceStartup;
            ReimportLoginMeshes();
            Debug.Log("[LoginForest] armed proof shot " + _shotPath);
        }

        if (EditorApplication.isPlaying)
        {
            if (!_diagApplied)
            {
                _diagApplied = true;
                string[] playArgs = System.Environment.GetCommandLineArgs();
                if (System.Array.IndexOf(playArgs, "-withoutBrushes") >= 0)
                {
                    foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    {
                        if (t != null && t.name == "Brushes")
                        {
                            t.gameObject.SetActive(false);
                            Debug.Log("[LoginForest] diagnostic capture without Brushes");
                        }
                    }
                }
                foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                {
                    if (r == null || r.sharedMaterial == null || r.sharedMaterial.shader == null)
                        continue;
                    string sn = r.sharedMaterial.shader.name;
                    if (sn.IndexOf("Terrain", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || sn.IndexOf("TerrainBase", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || sn.IndexOf("TerrainAlphamap", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        Debug.Log("[LoginForest] terrain renderer=" + r.name
                            + " shader=" + sn
                            + " layer0=" + (r.sharedMaterial.HasProperty("_Layer_0") ? r.sharedMaterial.GetTexture("_Layer_0") : null)
                            + " stack=" + (r.GetComponent<L2TerrainLayerStack>() != null));
                    }
                    if (r.name.IndexOf("lobby_back", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        Debug.Log("[LoginForest] lobby_back mat="
                            + (r.sharedMaterial != null ? r.sharedMaterial.name : "null")
                            + " tex=" + (r.sharedMaterial != null && r.sharedMaterial.HasProperty("_BaseMap")
                                ? r.sharedMaterial.GetTexture("_BaseMap") : null));
                    }
                }
            }
            if (File.Exists(_shotPath))
            {
                long size = new FileInfo(_shotPath).Length;
                if (size > 10000)
                {
                    var shell = GameObject.Find("L2SkyBackdrop");
                    if (shell != null)
                    {
                        var skyRenderer = shell.GetComponent<Renderer>();
                        foreach (Material material in skyRenderer.sharedMaterials)
                        {
                            Debug.Log("[L2SkyDiag] " + material.name
                                + " color=" + material.GetColor("_BaseColor")
                                + " blend=" + material.GetFloat("_SrcBlend") + "/" + material.GetFloat("_DstBlend")
                                + " map=" + material.GetTexture("_BaseMap")
                                + " opacity=" + material.GetTexture("_OpacityMap")
                                + " uv=" + material.GetTextureScale("_BaseMap") + "/" + material.GetTextureOffset("_BaseMap"));
                        }
                    }
                    foreach (Renderer renderer in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                    {
                        if (!renderer.name.Contains("sky", System.StringComparison.OrdinalIgnoreCase)
                            && !renderer.name.Contains("haze", System.StringComparison.OrdinalIgnoreCase)
                            && !renderer.name.Contains("cloud", System.StringComparison.OrdinalIgnoreCase))
                            continue;
                        Debug.Log("[L2SkyDiag] object=" + renderer.name
                            + " path=" + HierarchyPath(renderer.transform)
                            + " layer=" + LayerMask.LayerToName(renderer.gameObject.layer)
                            + " position=" + renderer.transform.position
                            + " materials=" + string.Join(",", System.Array.ConvertAll(renderer.sharedMaterials, m => m != null ? m.name : "null")));
                    }
                    foreach (Shader shader in UnityEngine.Object.FindObjectsByType<Shader>(FindObjectsSortMode.None))
                    {
                        if (shader.name.Contains("Ue2Chain") || shader.name.Contains("Sky"))
                            Debug.Log("[L2SkyDiag] shader=" + shader.name + " passCount=" + shader.passCount);
                    }
                    foreach (Camera camera in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
                    {
                        if (camera.enabled)
                            Debug.Log("[L2SkyDiag] camera=" + camera.name
                                + " clear=" + camera.clearFlags
                                + " mask=" + camera.cullingMask
                                + " depth=" + camera.depth
                                + " pos=" + camera.transform.position
                                + " skyRuntime=" + (camera.GetComponent<L2SkyBackdropRuntime>() != null));
                    }
                    Debug.Log("[LoginForest] proof shot ready bytes=" + size);                    Debug.Log("[LoginForest] proof shot ready bytes=" + size);
                    try
                    {
                        if (File.Exists(LoginForestPresenter.ShotPathFile))
                            File.Delete(LoginForestPresenter.ShotPathFile);
                    }
                    catch (IOException)
                    {
                    }

                    Exit(0);
                    return;
                }
            }

            if (_playDeadline <= 0)
                _playDeadline = EditorApplication.timeSinceStartup + 150.0;
            if (EditorApplication.timeSinceStartup > _playDeadline)
            {
                Debug.LogError("[LoginForest] timed out waiting for " + _shotPath);
                Exit(1);
            }

            return;
        }

        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            return;

        if (!_playRequested)
        {
            _playRequested = true;
            OpenMenuThenPlay();
            return;
        }

        if (EditorApplication.timeSinceStartup > _armedAt + 240.0)
        {
            Debug.LogError("[LoginForest] play mode did not start");
            Exit(1);
        }
    }

    static void ReimportLoginMeshes()
    {
        string[] files =
        {
            "Assets/Resources/Data/StaticMeshes/L2_Lobby/lobby_back.fbx",
            "Assets/Resources/Data/StaticMeshes/L2_Lobby/L2_Lobby_sky_elf.fbx",
        };
        for (int i = 0; i < files.Length; i++)
        {
            if (File.Exists(files[i]))
                AssetDatabase.ImportAsset(files[i], ImportAssetOptions.ForceUpdate);
        }

        ImportFolder("Assets/Resources/Data/StaticMeshes/Primitive_FieldOBJ_S");
        string[] deco =
        {
            "mushroom1", "mushroom3", "Aden_grass_M01", "Aden_grass_M03", "dion_grass008",
            "Sporemushroom1", "Sporemushroom2", "Sporemushroom3", "Oren_elf_grass0044",
            "oren_grass003", "dion_grass001", "poison_flower", "Aden_gardengrass002",
            "dion_grass007", "aden_Giantgrass01", "Aden_gardengrass006", "dion_grass010",
            "aden_Giantgrass02", "Aden_gardengrass005", "aden_Giantgrass03", "dion_grass011",
            "Aden_Stone006",
        };
        for (int i = 0; i < deco.Length; i++)
        {
            string path = "Assets/Resources/Data/StaticMeshes/field_deco_S/" + deco[i] + ".fbx";
            if (File.Exists(path))
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }

        AssetDatabase.Refresh();
    }

    static void ImportFolder(string folder)
    {
        if (!Directory.Exists(folder))
            return;
        string[] fbx = Directory.GetFiles(folder, "*.fbx");
        for (int i = 0; i < fbx.Length; i++)
            AssetDatabase.ImportAsset(fbx[i].Replace('\\', '/'), ImportAssetOptions.ForceUpdate);
    }

    static string HierarchyPath(Transform transform)
    {
        string path = transform.name;
        while (transform.parent != null)
        {
            transform = transform.parent;
            path = transform.name + "/" + path;
        }
        return path;
    }

    static void OpenMenuThenPlay()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += OpenMenuThenPlay;
            return;
        }

        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != MenuScenePath)
            EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single);

        System.Type gameView = typeof(Editor).Assembly.GetType("UnityEditor.GameView");
        if (gameView != null)
        {
            EditorWindow window = EditorWindow.GetWindow(gameView, false, null, false);
            if (window != null)
                window.minSize = new Vector2(1280, 720);
        }

        EditorApplication.isPlaying = true;
    }

    static int _exitCode;

    static void Exit(int code)
    {
        if (_exitQueued)
            return;
        _exitQueued = true;
        _exitCode = code;
        if (EditorApplication.isPlaying)
            EditorApplication.isPlaying = false;
        EditorApplication.update += QuitWhenIdle;
    }

    static void QuitWhenIdle()
    {
        if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode
            || EditorApplication.isCompiling || EditorApplication.isUpdating)
            return;
        EditorApplication.update -= QuitWhenIdle;
        if (Application.isBatchMode || IsCliProofRun())
            EditorApplication.Exit(_exitCode);
    }

    static bool IsCliProofRun()
    {
        string[] args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], "-fineage-login-forest-shot", System.StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}
