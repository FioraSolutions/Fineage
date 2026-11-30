using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Camera-relative placement and UV playback of the official SkyZone shell.</summary>
[DisallowMultipleComponent]
public sealed class L2SkyBackdropRuntime : MonoBehaviour
{
    [Serializable]
    sealed class MaterialRuntime
    {
        public Material material;
        public L2Ue2MaterialChain.Eval eval;
    }

    public static Action<Camera> BindSkyToCamera;

    /// <summary>The baked Lobby tile owns an original SkyZone, not a global skybox.</summary>
    public static bool UsesOriginalSkyZone(Camera camera)
    {
        return camera != null && camera.GetComponent<L2SkyBackdropRuntime>() != null;
    }

    public struct SkyBatch
    {
        public string name;
        public Mesh mesh;
        public Matrix4x4 matrix;
        public Material material;
        public int submesh;
        public int order;
    }

    static readonly List<L2SkyBackdropRuntime> Live = new List<L2SkyBackdropRuntime>();
    readonly List<MaterialRuntime> _materials = new List<MaterialRuntime>();
    bool _bound;
    Camera _camera;
    Transform _shell;
    Transform _sun;
    Mesh _sunMesh;
    Material _sunMaterial;
    Vector3 _skyZoneLocation;
    Vector3 _sunLocalPosition;

    public static L2SkyBackdropRuntime Ensure(Camera camera)
    {
        if (camera == null)
            return null;
        L2SkyBackdropRuntime runtime = camera.GetComponent<L2SkyBackdropRuntime>();
        if (runtime == null)
            runtime = camera.gameObject.AddComponent<L2SkyBackdropRuntime>();
        runtime._camera = camera;
        return runtime;
    }

    void Awake()
    {
        Bind();
    }

    void OnEnable()
    {
        Bind();
        if (!Live.Contains(this))
            Live.Add(this);
        BindSkyToCamera += OnCameraRendering;
    }

    void OnDisable()
    {
        Live.Remove(this);
        BindSkyToCamera -= OnCameraRendering;
    }

    void OnCameraRendering(Camera camera)
    {
        if (_bound && camera == _camera)
            FollowCamera();
    }

    void Bind()
    {
        if (_bound)
            return;
        if (_camera == null)
            _camera = GetComponent<Camera>();
        if (_camera == null)
        {
            Debug.LogError("[L2Sky] backdrop runtime has no camera");
            return;
        }

        TextAsset vistaJson = Resources.Load<TextAsset>(L2LoginVistaPose.ResourcePath);
        if (vistaJson == null)
        {
            Debug.LogError("[L2Sky] missing original SkyZoneInfo0 data in Resources/"
                + L2LoginVistaPose.ResourcePath + ".json");
            return;
        }
        L2LoginVistaFile vista = L2LoginVistaPose.Parse(vistaJson.text);
        if (vista == null)
            return;
        if (vista.skyZone == null || vista.skyZone.location == null)
        {
            Debug.LogError("[L2Sky] SkyZoneInfo0 is missing from LoginVista.json; "
                + "run tools/interlude-extract/build_login_vista.py");
            return;
        }
        L2LoginVistaVec location = vista.skyZone.location;
        _skyZoneLocation = VectorUtils.ConvertPosToUnity(new Vector3(location.x, location.y, location.z));

        GameObject prefab = Resources.Load<GameObject>("Data/Maps/l2_lobby/SkyBackdrop");
        if (prefab == null)
        {
            Debug.LogError("[L2Sky] missing Resources/Data/Maps/l2_lobby/SkyBackdrop.prefab; "
                + "run Fineage/Login/Rebuild l2_lobby sky only");
            return;
        }
        Transform shell = FindShell();
        if (shell == null)
            shell = Instantiate(prefab).transform;
        shell.name = "L2SkyBackdrop";
        _shell = shell;
        L2SkyBackdropMaterial.SetLayerRecursively(shell.gameObject);
        shell.localRotation = Quaternion.identity;
        Renderer renderer = shell.GetComponent<Renderer>();
        if (renderer == null)
        {
            Debug.LogError("[L2Sky] baked sky shell has no MeshRenderer");
            return;
        }
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.allowOcclusionWhenDynamic = false;
        // UE2 FSkySceneNode uses ViewOrigin - SkyZone.Location. Never leave
        // this small shell at its remote world position, away from the camera.
        // Put the shell at its exact camera-relative position before it can be
        // collected by a render pass (no one-frame stale-world-position draw).
        // Material pass names and original material modifiers are resolved by
        // the shared material setup, not logged/replaced during presentation.
        FollowCamera();

        try
        {
            Dictionary<string, string> props = L2SkyBackdropMaterial.LoadProps();
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i];
                if (material == null)
                    throw new InvalidOperationException("[L2Sky] null material on baked sky shell");
                string leaf = material.name.Replace("L2Sky_", "");
                L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(leaf, props);
                if (eval.Errors.Count > 0)
                    throw new InvalidOperationException("[L2Sky] baked material " + leaf
                        + ": " + string.Join("; ", eval.Errors));
                _materials.Add(new MaterialRuntime { material = material, eval = eval });
            }
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            return;
        }
        try
        {
            BindSkySun(vista.skySun);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            return;
        }
        _bound = true;
    }

    void BindSkySun(L2LoginVistaSkySun data)
    {
        if (data == null || data.location == null)
            throw new InvalidOperationException("[L2Sky] original SkyZone NSun0 is missing; run build_login_vista.py");
        if (data.skin != "import:Engine:Texture:Sun01")
            throw new InvalidOperationException("[L2Sky] unsupported NSun0 skin " + data.skin);
        Texture2D texture = Resources.Load<Texture2D>("Data/Textures/l2_skies/Sun01");
        _sunMesh = L2SkyBackdropMaterial.CreateSunQuad(data.radius, data.sunScale);
        _sunMaterial = L2SkyBackdropMaterial.CreateSkySun(texture);
        var sun = new GameObject("NSun0");
        _sun = sun.transform;
        _sun.SetParent(_shell, false);
        L2SkyBackdropMaterial.SetLayerRecursively(sun);
        sun.AddComponent<MeshFilter>().sharedMesh = _sunMesh;
        MeshRenderer renderer = sun.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = _sunMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.allowOcclusionWhenDynamic = false;
        _sunLocalPosition = VectorUtils.ConvertPosToUnity(new Vector3(
            data.location.x, data.location.y, data.location.z)) - _skyZoneLocation;
    }

    void OnDestroy()
    {
        if (_sunMesh != null)
            Destroy(_sunMesh);
        if (_sunMaterial != null)
            Destroy(_sunMaterial);
    }

    Transform FindShell()
    {
        GameObject[] roots = gameObject.scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i].name == "L2SkyBackdrop")
                return roots[i].transform;
        }
        return null;
    }

    void LateUpdate()
    {
        if (!_bound)
            return;
        FollowCamera();
        float time = Time.unscaledTime;
        for (int i = 0; i < _materials.Count; i++)
        {
            MaterialRuntime entry = _materials[i];
            if (entry.material != null)
                L2Ue2MaterialApply.ApplyUv(entry.material, entry.eval, time);
        }
    }

    void FollowCamera()
    {
        if (_shell == null || _camera == null)
            return;
        // FSkySceneNode only changes the view origin. The geometry retains its
        // original UU dimensions; SkyZoneInfo.DrawScale does not scale it.
        _shell.localScale = Vector3.one;
        _shell.position = SkyShellPosition(_camera.transform.position, _skyZoneLocation);
        if (_sun != null)
        {
            _sun.localPosition = _sunLocalPosition;
            _sun.rotation = Quaternion.LookRotation(_camera.transform.position - _sun.position, _camera.transform.up);
        }
    }

    public static List<SkyBatch> Collect(Camera camera)
    {
        var batches = new List<SkyBatch>();
        for (int i = Live.Count - 1; i >= 0; i--)
        {
            L2SkyBackdropRuntime runtime = Live[i];
            if (runtime == null)
            {
                Live.RemoveAt(i);
                continue;
            }
            if (!runtime._bound || runtime._camera != camera || runtime._shell == null)
                continue;
            MeshFilter filter = runtime._shell.GetComponent<MeshFilter>();
            MeshRenderer renderer = runtime._shell.GetComponent<MeshRenderer>();
            if (filter == null || filter.sharedMesh == null || renderer == null || !renderer.enabled)
                continue;
            Material[] materials = renderer.sharedMaterials;
            for (int submesh = 0; submesh < filter.sharedMesh.subMeshCount; submesh++)
            {
                if (submesh >= materials.Length || materials[submesh] == null)
                    continue;
                Material material = materials[submesh];
                batches.Add(new SkyBatch
                {
                    name = material.name,
                    mesh = filter.sharedMesh,
                    matrix = runtime._shell.localToWorldMatrix,
                    material = material,
                    submesh = submesh,
                    order = material.GetInt("_L2SkyOrder"),
                });
            }
            if (runtime._sun != null && runtime._sunMesh != null && runtime._sunMaterial != null)
            {
                batches.Add(new SkyBatch
                {
                    name = "NSun0",
                    mesh = runtime._sunMesh,
                    matrix = runtime._sun.localToWorldMatrix,
                    material = runtime._sunMaterial,
                    submesh = 0,
                    order = 3,
                });
            }
        }
        batches.Sort((a, b) => a.order.CompareTo(b.order));
        return batches;
    }

    public static Vector3 SkyShellPosition(Vector3 cameraPosition, Vector3 scaledSkyZoneLocation)
    {
        return cameraPosition - scaledSkyZoneLocation;
    }
}
