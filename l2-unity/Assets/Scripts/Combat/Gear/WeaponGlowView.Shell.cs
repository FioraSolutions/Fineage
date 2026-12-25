using System.Collections.Generic;
using UnityEngine;

public sealed partial class WeaponGlowView
{
    public const string EnchantAuraShaderName = "L2/Effects/EnchantAura";
    public const string RangesampleResourcesPath = "Data/Animations/LineageWeapons/rangesample";
    public const string AuraFacesResourcesPrefix = "Data/SysTextures/LineageEffectsTextures/etc/";

    // Unproven: native draw order unproven. The shell writes depth (ZWrite On), so drawing it
    // one queue step above c_u effect materials (3000) prevents hiding wisps inside the shell.
    public const int ShellRenderQueue = 3001;

    static readonly int CubePropId = Shader.PropertyToID("_Cube");
    static readonly int Color1PropId = Shader.PropertyToID("_Color1");
    static readonly int Color2PropId = Shader.PropertyToID("_Color2");
    static readonly int FadePeriodPropId = Shader.PropertyToID("_FadePeriod");

    // LineageEffectsTextures Aura001_Cube face order: +X, -X, +Y, -Y, +Z, -Z
    static readonly string[] AuraFaceNames =
    {
        "aura001_0",
        "aura001_1",
        "aura001_2",
        "aura001_2",
        "aura001_2",
        "aura001_5",
    };

    static readonly CubemapFace[] CubeFaceOrder =
    {
        CubemapFace.PositiveX,
        CubemapFace.NegativeX,
        CubemapFace.PositiveY,
        CubemapFace.NegativeY,
        CubemapFace.PositiveZ,
        CubemapFace.NegativeZ,
    };

    static readonly Dictionary<int, Material> SharedMaterialsByLevel = new Dictionary<int, Material>();
    static Cubemap _sharedAuraCubemap;
    static Mesh _sharedRangesampleMesh;
    static bool _loggedMissingShader;
    static bool _loggedMissingMesh;
    static bool _loggedMissingFaces;

    partial void ApplyShell(ResolvedWeaponGlow state)
    {
        if (!state.ShowShell)
        {
            if (_shellChild != null)
                _shellChild.SetActive(false);
            return;
        }

        Mesh shellMesh = LoadShellMesh();
        if (shellMesh == null)
        {
            if (_shellChild != null)
                _shellChild.SetActive(false);
            return;
        }

        Material sharedMat = GetOrCreateSharedShellMaterial(state.EnchantLevel, state.Modulation);
        if (sharedMat == null)
        {
            if (_shellChild != null)
                _shellChild.SetActive(false);
            return;
        }

        EnsureShellChild(shellMesh);
        WeaponGlowAxis.ComputeShellPose(
            state.ShellScaleUe,
            state.ShellOffsetUe,
            out _,
            out Vector3 localPos,
            out Quaternion localRot,
            out Vector3 localScale);

        Transform t = _shellChild.transform;
        t.localPosition = localPos;
        t.localRotation = localRot;
        t.localScale = localScale;
        _shellChild.layer = gameObject.layer;

        MeshRenderer mr = _shellChild.GetComponent<MeshRenderer>();
        if (mr != null && mr.sharedMaterial != sharedMat)
            mr.sharedMaterial = sharedMat;

        _shellChild.SetActive(true);
    }

    void EnsureShellChild(Mesh shellMesh)
    {
        if (_shellChild == null)
        {
            Transform existing = transform.Find(ShellChildName);
            _shellChild = existing != null ? existing.gameObject : new GameObject(ShellChildName);
            _shellChild.transform.SetParent(transform, false);
        }

        MeshFilter mf = _shellChild.GetComponent<MeshFilter>();
        if (mf == null)
            mf = _shellChild.AddComponent<MeshFilter>();
        if (mf.sharedMesh != shellMesh)
            mf.sharedMesh = shellMesh;

        MeshRenderer mr = _shellChild.GetComponent<MeshRenderer>();
        if (mr == null)
            mr = _shellChild.AddComponent<MeshRenderer>();
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
    }

    public static Mesh LoadShellMesh()
    {
        if (_sharedRangesampleMesh != null)
            return _sharedRangesampleMesh;

        GameObject prefab = Resources.Load<GameObject>(RangesampleResourcesPath);
        if (prefab != null)
        {
            MeshFilter mf = prefab.GetComponentInChildren<MeshFilter>(true);
            if (mf != null && mf.sharedMesh != null)
            {
                _sharedRangesampleMesh = mf.sharedMesh;
                return _sharedRangesampleMesh;
            }
        }

        if (!_loggedMissingMesh)
        {
            _loggedMissingMesh = true;
            Debug.LogError("[WeaponGlowView] Missing shell mesh at Resources/" + RangesampleResourcesPath + ". Drawing nothing.");
        }
        return null;
    }

    public static Material GetOrCreateSharedShellMaterial(int level, EnchantEffectModulationResult modulation)
    {
        int key = level > EnchantEffectTable.MaxExplicitLevel ? EnchantEffectTable.MaxExplicitLevel + 1 : level;
        if (SharedMaterialsByLevel.TryGetValue(key, out Material cached) && cached != null)
            return cached;

        Shader shader = Shader.Find(EnchantAuraShaderName);
        if (shader == null)
        {
            if (!_loggedMissingShader)
            {
                _loggedMissingShader = true;
                Debug.LogError("[WeaponGlowView] Missing shader '" + EnchantAuraShaderName + "'. Drawing nothing.");
            }
            return null;
        }

        Cubemap cube = GetOrBuildAuraCubemap();
        if (cube == null)
            return null;

        var mat = new Material(shader)
        {
            name = "EnchantAura_Lv" + key,
            renderQueue = ShellRenderQueue
        };
        mat.SetTexture(CubePropId, cube);
        mat.SetColor(Color1PropId, modulation.Color1);
        mat.SetColor(Color2PropId, modulation.Color2);
        mat.SetFloat(FadePeriodPropId, 1.0f);

        SharedMaterialsByLevel[key] = mat;
        return mat;
    }

    public static Cubemap GetOrBuildAuraCubemap()
    {
        if (_sharedAuraCubemap != null)
            return _sharedAuraCubemap;

        var faces = new Texture2D[6];
        for (int i = 0; i < 6; i++)
        {
            string path = AuraFacesResourcesPrefix + AuraFaceNames[i];
            faces[i] = Resources.Load<Texture2D>(path);
            if (faces[i] == null)
            {
                if (!_loggedMissingFaces)
                {
                    _loggedMissingFaces = true;
                    Debug.LogError("[WeaponGlowView] Missing cubemap face texture at Resources/" + path + ". Drawing nothing.");
                }
                return null;
            }
        }

        _sharedAuraCubemap = BuildCubemapFromFaces(faces, "Aura001_Cube");
        return _sharedAuraCubemap;
    }

    /// <summary>
    /// Builds a Cubemap from 6 Texture2D faces (+X, -X, +Y, -Y, +Z, -Z), flipping rows vertically
    /// because Texture2D.GetPixels runs bottom-to-top while Cubemap.SetPixels runs top-to-bottom.
    /// </summary>
    public static Cubemap BuildCubemapFromFaces(Texture2D[] faces, string name = "Aura001_Cube")
    {
        if (faces == null || faces.Length != 6 || faces[0] == null)
            return null;

        int size = faces[0].width;
        if (size <= 0 || faces[0].height != size)
        {
            Debug.LogError("[WeaponGlowView] Invalid cubemap face dimensions: " + faces[0].width + "x" + faces[0].height);
            return null;
        }

        var cube = new Cubemap(size, TextureFormat.RGBA32, false)
        {
            name = name,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        Color[] flipped = new Color[size * size];
        for (int f = 0; f < 6; f++)
        {
            Texture2D src = faces[f];
            if (src == null || src.width != size || src.height != size)
            {
                if (Application.isPlaying)
                    Destroy(cube);
                else
                    DestroyImmediate(cube);
                Debug.LogError("[WeaponGlowView] Mismatched or missing cubemap face at index " + f);
                return null;
            }

            Color[] pixels = src.GetPixels();
            for (int y = 0; y < size; y++)
            {
                int srcRow = (size - 1 - y) * size;
                int dstRow = y * size;
                System.Array.Copy(pixels, srcRow, flipped, dstRow, size);
            }
            cube.SetPixels(flipped, CubeFaceOrder[f]);
        }

        cube.Apply(false, false);
        return cube;
    }

    public static void ClearSharedShellCacheForTests()
    {
        foreach (var kv in SharedMaterialsByLevel)
        {
            if (kv.Value != null)
            {
                if (Application.isPlaying)
                    Destroy(kv.Value);
                else
                    DestroyImmediate(kv.Value);
            }
        }
        SharedMaterialsByLevel.Clear();

        if (_sharedAuraCubemap != null)
        {
            if (Application.isPlaying)
                Destroy(_sharedAuraCubemap);
            else
                DestroyImmediate(_sharedAuraCubemap);
            _sharedAuraCubemap = null;
        }
        _sharedRangesampleMesh = null;
        _loggedMissingShader = false;
        _loggedMissingMesh = false;
        _loggedMissingFaces = false;
    }
}
