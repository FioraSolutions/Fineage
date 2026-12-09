using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

/// <summary>
/// Login camera host. The vista itself is the baked l2_lobby tile plus
/// <see cref="L2LoginVista"/> (dump camera, zone fog, sun). This no longer
/// builds a side forest or overrides FOV.
/// </summary>
public sealed class LoginForestPresenter : MonoBehaviour
{
    const string ActorsResource = "Data/Maps/l2_lobby/Meta/LoginForestActors";
    public const string RootName = "LoginForest";
    public const string ShotPathFile = "/tmp/fineage-login-forest.outpath";

    const float JungleScroll = 0.0022f;
    struct FoliageSway
    {
        public Transform Transform;
        public Quaternion BaseLocal;
        public float Phase;
        public float AmpDeg;
        public float Speed;
    }

    static readonly string[] TextureRoots =
    {
        "Data/Textures/L2_Lobby_T",
        "Data/Textures/Primitive_FieldOBJ_T",
        "Data/Textures/field_deco_T",
        "Data/Textures/field_deco_S",
        "Data/Textures/oren_tree_t",
        "Data/Textures/speaking_tree_t",
        "Data/Textures/V_Obj_T",
        "Data/Textures/dion_tree_t",
        "Data/Textures/FX_E_T",
        "Data/Textures/lobby_terrain_t",
    };

    static readonly string[] ViewLayers =
    {
        "Default", "TransparentFX", "Terrain", "Water", "StaticMesh",
        "Brush", "Deco", "L2Sky", "L2Haze", "L2Clouds",
    };

    Camera _camera;
    bool _fogWas;
    Color _fogColorWas;
    FogMode _fogModeWas;
    float _fogStartWas;
    float _fogEndWas;
    float _fogDensityWas;
    Color _ambientWas;
    AmbientMode _ambientModeWas;
    Material _skyWas;
    bool _savedEnv;
    GameObject _sun;
    int _savedCullingMask;
    bool _savedCulling;
    CameraClearFlags _savedClearFlags;
    Color _savedBg;
    float _savedFov;
    float _savedNear;
    float _savedFar;
    Material _jungleMat;
    Material _terrainMat;
    int _drawLayer;
    bool _live;
    readonly List<Renderer> _hiddenLobby = new List<Renderer>(64);
    readonly List<FoliageSway> _sway = new List<FoliageSway>(256);

    public static void Present(Camera loginCamera)
    {
        if (loginCamera == null)
            return;
        LoginForestPresenter p = loginCamera.GetComponent<LoginForestPresenter>();
        if (p == null)
            p = loginCamera.gameObject.AddComponent<LoginForestPresenter>();
        p.Apply(loginCamera);
    }

    public static void DismissVistaOnly()
    {
        GameObject root = GameObject.Find(RootName);
        if (root != null)
            root.SetActive(false);

        LoginForestPresenter[] hosts = FindObjectsByType<LoginForestPresenter>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < hosts.Length; i++)
        {
            if (hosts[i] != null)
                hosts[i].RestoreVista();
        }
    }

    public static void Dismiss()
    {
        DismissVistaOnly();
        LoginForestMusic.Stop();
        LobbyAccountRenderSettings.Release();
        LoginForestPresenter[] hosts = FindObjectsByType<LoginForestPresenter>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < hosts.Length; i++)
        {
            if (hosts[i] != null)
                hosts[i].DeactivateLoginSun();
        }
    }

    void OnDisable()
    {
        Restore();
    }

    void LateUpdate()
    {
        if (!_live)
            return;

        // lobby_back has no texture modifier in the original Lobby.unr.
        // UV motion belongs to the L2_Skies FinalBlend chain only.
        LoginForestMusic.TickVolume();
    }

    void Apply(Camera cam)
    {
        _camera = cam;
        Remember(cam);
        L2LoginVista.Apply(cam);
        // Lobby static-mesh foliage (BigLeaf / INDeco) is imported opaque; UE2
        // AlphaTest must be applied after the tile renderers exist.
        EnsureUe2MaterialRuntime();
        L2Ue2MaterialRuntime.RebuildAll();
        StartCoroutine(RebuildUe2MaterialsNextFrame());
        _live = true;
        LoginForestMusic.Play();
        Debug.Log("[LoginForest] vista fov=" + cam.fieldOfView + " actor=" + cam.transform.position);

        if (File.Exists(ShotPathFile))
            StartCoroutine(CaptureProof());
    }

    void EnsureUe2MaterialRuntime()
    {
        if (FindObjectsByType<L2Ue2MaterialRuntime>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length > 0)
            return;
        // Login often has no World yet. Host the UE2 cutout driver on the login
        // camera so BigLeaf / INDeco AlphaTest still applies.
        World world = FindFirstObjectByType<World>();
        GameObject host = world != null ? world.gameObject : gameObject;
        host.AddComponent<L2Ue2MaterialRuntime>();
        Debug.Log("[LoginForest] added L2Ue2MaterialRuntime on " + host.name);
    }

    IEnumerator RebuildUe2MaterialsNextFrame()
    {
        yield return null;
        L2Ue2MaterialRuntime.RebuildAll();
        LogFoliageCutoutSample();
    }

    static void LogFoliageCutoutSample()
    {
        Renderer[] rends = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        int checkedN = 0;
        int cutout = 0;
        int opaque = 0;
        for (int i = 0; i < rends.Length; i++)
        {
            Renderer r = rends[i];
            if (r == null || r.sharedMaterial == null)
                continue;
            string n = r.sharedMaterial.name;
            if (n.IndexOf("BigLeaf", StringComparison.OrdinalIgnoreCase) < 0
                && n.IndexOf("INDeco", StringComparison.OrdinalIgnoreCase) < 0
                && n.IndexOf("grass", StringComparison.OrdinalIgnoreCase) < 0)
                continue;
            // A material without a UE2 Shader dump is a raw texture in the original (e.g.
            // Primitive_INDecotree_01, an RGB trunk): it has no Opacity/AlphaTest state to apply.
            if (!L2TwoSidedMaterials.Props.ContainsKey(L2TwoSidedMaterials.BaseName(n)))
                continue;
            checkedN++;
            Material m = r.sharedMaterial;
            string shaderName = m.shader != null ? m.shader.name : "null";
            bool treeLeaf = shaderName == L2Ue2MaterialApply.TreeLeafShaderName;
            bool urpClip = m.HasProperty("_AlphaClip") && m.GetFloat("_AlphaClip") > 0.5f
                && m.IsKeywordEnabled("_ALPHATEST_ON");
            bool l2Grass = shaderName.IndexOf("L2Grass", StringComparison.OrdinalIgnoreCase) >= 0;
            if (treeLeaf || urpClip)
                cutout++;
            else if (l2Grass)
            {
                // L2Grass has its own alpha threshold + wind; not URP _AlphaClip.
            }
            else
            {
                opaque++;
                if (opaque <= 8)
                    Debug.LogError("[LoginForest] foliage still opaque mat=" + m.name
                        + " shader=" + shaderName
                        + " renderer=" + r.name);
            }
        }
        Debug.Log("[LoginForest] foliage cutout sample checked=" + checkedN
            + " cutout=" + cutout + " opaque=" + opaque);
    }

    // StaticMeshActor73 has no MaterialOverride or texture modifier in the
    // original map. Its imported opaque Jungle03 is left entirely unchanged.
    void RestoreHiddenLobby()
    {
        for (int i = 0; i < _hiddenLobby.Count; i++)
        {
            if (_hiddenLobby[i] != null)
                _hiddenLobby[i].enabled = true;
        }

        _hiddenLobby.Clear();
    }

    void PushEnv()
    {
        LobbyAccountRenderSettings.Apply();
        _savedEnv = true;
        if (_sun != null)
            _sun.SetActive(true);
    }

    void PopEnv()
    {
        if (!_savedEnv)
            return;
        LobbyAccountRenderSettings.Release();
        if (_sun != null)
            _sun.SetActive(false);
        _savedEnv = false;
    }

    void Remember(Camera cam)
    {
        if (_savedCulling)
            return;
        _savedCullingMask = cam.cullingMask;
        _savedClearFlags = cam.clearFlags;
        _savedBg = cam.backgroundColor;
        _savedFov = cam.fieldOfView;
        _savedNear = cam.nearClipPlane;
        _savedFar = cam.farClipPlane;
        _savedCulling = true;
    }

    void RestoreVista()
    {
        L2LoginVista.Restore();
        _live = false;
        _sway.Clear();
        RestoreHiddenLobby();

        LoginJungleFillPass pass = _camera != null ? _camera.GetComponent<LoginJungleFillPass>() : null;
        if (pass != null)
            Destroy(pass);

        if (_camera != null)
        {
            Transform card = _camera.transform.Find("LoginJungleCard");
            if (card != null)
                Destroy(card.gameObject);
            Transform screenGround = _camera.transform.Find("LoginScreenGround");
            if (screenGround != null)
                Destroy(screenGround.gameObject);
        }

        // This is the original shared material, not a runtime clone.
        _jungleMat = null;

        _terrainMat = null;

        if (_camera == null || !_savedCulling)
            return;
        _camera.cullingMask = _savedCullingMask;
        _camera.clearFlags = _savedClearFlags;
        _camera.backgroundColor = _savedBg;
        _camera.fieldOfView = _savedFov;
        _camera.nearClipPlane = _savedNear;
        _camera.farClipPlane = _savedFar;
        _savedCulling = false;
    }

    void DeactivateLoginSun()
    {
        if (_sun != null)
            _sun.SetActive(false);
        _savedEnv = false;
    }

    void Restore()
    {
        RestoreVista();
        LoginForestMusic.Stop();
        PopEnv();
    }

    IEnumerator CaptureProof()
    {
        string path;
        try
        {
            path = File.ReadAllText(ShotPathFile).Trim();
        }
        catch (IOException)
        {
            yield break;
        }

        if (string.IsNullOrEmpty(path))
            yield break;

        bool loginShown = false;
        for (int i = 0; i < 600; i++)
        {
            UIDocument[] docs = FindObjectsByType<UIDocument>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            bool splashGone = true;
            loginShown = false;
            for (int d = 0; d < docs.Length; d++)
            {
                if (docs[d] == null || docs[d].rootVisualElement == null)
                    continue;
                VisualElement splash = docs[d].rootVisualElement.Q("InterludeSplash");
                if (splash != null && splash.parent != null)
                    splashGone = false;
                VisualElement login = docs[d].rootVisualElement.Q("LoginWindow");
                float width = login != null ? login.resolvedStyle.width : 0f;
                if (login != null && login.resolvedStyle.display != DisplayStyle.None && width > 200f)
                    loginShown = true;
            }

            if (splashGone && loginShown)
                break;
            yield return null;
        }

        if (!loginShown)
            Debug.LogError("[LoginForest] LoginWindow was not up after 600 frames; writing the vista shot anyway");

        // LoadingCamera must be gone before any proof capture. Waiting only for
        // LoginWindow used to capture the not-yet-presented additive lobby or a
        // second camera with clearFlags=Nothing over the actual forest.
        for (int i = 0; i < 600; i++)
        {
            bool loading = false;
            Camera[] cameras = FindObjectsByType<Camera>(FindObjectsSortMode.None);
            for (int c = 0; c < cameras.Length; c++)
            {
                if (cameras[c].enabled && cameras[c].name == "LoadingCamera")
                    loading = true;
            }
            if (!loading && UnityEngine.SceneManagement.SceneManager
                .GetSceneByName("l2_lobby").isLoaded)
                break;
            yield return null;
        }

        // Yebis and the original material chains settle after presentation.
        // Keep a fixed post-load interval for every capture, including CLI.
        yield return new WaitForSecondsRealtime(12f);
        for (int i = 0; i < 8; i++)
            yield return new WaitForEndOfFrame();

        string[] args = System.Environment.GetCommandLineArgs();
        if (System.Array.IndexOf(args, "-withoutBrushes") >= 0)
        {
            Transform[] transforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int t = 0; t < transforms.Length; t++)
            {
                if (transforms[t] != null && transforms[t].name == "Brushes")
                {
                    transforms[t].gameObject.SetActive(false);
                    Debug.Log("[LoginForest] diagnostic capture without Brushes");
                }
            }
        }

        MeshRenderer[] rends = FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
        for (int r = 0; r < rends.Length; r++)
        {
            MeshRenderer mr = rends[r];
            if (mr == null || mr.sharedMaterial == null || mr.sharedMaterial.shader == null)
                continue;
            string sn = mr.sharedMaterial.shader.name;
            if (sn.IndexOf("Terrain", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                Texture layers = mr.sharedMaterial.HasProperty("_Layers")
                    ? mr.sharedMaterial.GetTexture("_Layers") : null;
                Texture splats = mr.sharedMaterial.HasProperty("_Splatmaps")
                    ? mr.sharedMaterial.GetTexture("_Splatmaps") : null;
                Debug.Log("[LoginForest] terrain renderer=" + mr.name
                    + " enabled=" + mr.enabled
                    + " shader=" + sn
                    + " layer0=" + (mr.sharedMaterial.HasProperty("_Layer_0")
                        ? mr.sharedMaterial.GetTexture("_Layer_0") : null)
                    + " layers=" + layers
                    + " splats=" + splats
                    + " stack=" + (mr.GetComponent<L2TerrainLayerStack>() != null)
                    + " bounds=" + mr.bounds);
            }
            if (mr.name.IndexOf("lobby_back", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                Debug.Log("[LoginForest] lobby_back enabled=" + mr.enabled
                    + " mat=" + mr.sharedMaterial.name
                    + " tex=" + (mr.sharedMaterial.HasProperty("_BaseMap")
                        ? mr.sharedMaterial.GetTexture("_BaseMap") : null)
                    + " pos=" + mr.transform.position
                    + " scale=" + mr.transform.lossyScale);
            }
        }
        if (_camera != null)
        {
            Ray ray = _camera.ViewportPointToRay(new Vector3(0.5f, 0.25f, 0f));
            if (Physics.Raycast(ray, out RaycastHit hit, 500f))
                Debug.Log("[LoginForest] path ray hit=" + hit.collider.name
                    + " dist=" + hit.distance + " point=" + hit.point
                    + " layer=" + LayerMask.LayerToName(hit.collider.gameObject.layer));
            else
                Debug.LogError("[LoginForest] path ray hit nothing — fog/clear shows through the path");
        }

        Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
        if (shot == null)
        {
            Debug.LogError("[LoginForest] ScreenCapture returned null; no proof shot written to " + path);
            yield break;
        }
        byte[] png = shot.EncodeToPNG();
        Destroy(shot);
        string dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        File.WriteAllBytes(path, png);
        Debug.Log("[LoginForest] wrote " + path);
    }

    [Serializable]
    class LoginForestFile
    {
        public LoginForestVec camera;
        public LoginForestFog fog;
        public LoginForestActor[] actors;
    }

    [Serializable]
    class LoginForestVec
    {
        public float x, y, z, pitch, yaw, roll, fov;
    }

    [Serializable]
    class LoginForestFog
    {
        public float r, g, b, startUu, endUu;
    }

    [Serializable]
    class LoginForestActor
    {
        public string mesh;
        public float x, y, z, pitch, yaw, roll, sx, sy, sz;
    }
}
