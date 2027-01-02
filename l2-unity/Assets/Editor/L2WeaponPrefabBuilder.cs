#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// After LineageWeapons FBX import, bake loadable prefabs like the handmade swords:
/// mesh + L2/World/ActorEnvSpecular on the root, Sword_Tip / Sword_Base children. Does not overwrite existing prefabs.
/// </summary>
public class L2WeaponPrefabBuilder : AssetPostprocessor
{
    const string ModelsFolder = "Assets/Resources/Data/Animations/LineageWeapons/Models";
    const string PrefabFolder = "Assets/Resources/Data/Animations/LineageWeapons";
    const string TexFolder = "Assets/Resources/Data/SysTextures/LineageWeaponsTex";
    const string MatFolder = TexFolder + "/Materials";
    static readonly string[] TexMapPaths =
    {
        "Assets/Scripts/Tools/Terrain/Blender/sword_tex_map.txt",
        "Assets/Scripts/Tools/Terrain/Blender/weapon_tex_map.txt",
    };

    static bool _queued;

    static void OnPostprocessAllAssets(
        string[] importedAssets,
        string[] deletedAssets,
        string[] movedAssets,
        string[] movedFromAssetPaths)
    {
        for (int i = 0; i < importedAssets.Length; i++)
        {
            string path = importedAssets[i].Replace('\\', '/');
            if (!path.StartsWith(ModelsFolder) || !path.EndsWith(".fbx"))
                continue;
            QueueBuild();
            return;
        }
    }

    [MenuItem("L2/Weapons/Build Missing Weapon Prefabs")]
    public static void BuildAllMenu()
    {
        int n = BuildMissingPrefabs();
        Debug.Log("[L2WeaponPrefabBuilder] built " + n + " prefabs");
    }

    public static void BuildAll()
    {
        BuildMissingPrefabs();
    }

    static void QueueBuild()
    {
        if (_queued)
            return;
        _queued = true;
        EditorApplication.delayCall += () =>
        {
            _queued = false;
            BuildMissingPrefabs();
        };
    }

    /// <summary>Rebuild the loadable prefab for one LineageWeapons mesh after FBX repair.</summary>
    public static bool TryRebuildPrefabForName(string meshName)
    {
        if (string.IsNullOrEmpty(meshName))
            return false;
        string fbxPath = ModelsFolder + "/" + meshName + ".fbx";
        string prefabPath = PrefabFolder + "/" + meshName + ".prefab";
        Dictionary<string, string> texMap = LoadTexMap();
        if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null)
            AssetDatabase.DeleteAsset(prefabPath);
        return TryBuildPrefab(fbxPath, prefabPath, meshName, texMap);
    }

    public static int BuildMissingPrefabs()
    {
        if (!AssetDatabase.IsValidFolder(ModelsFolder) || !AssetDatabase.IsValidFolder(PrefabFolder))
            return 0;

        Dictionary<string, string> texMap = LoadTexMap();
        string[] fbxGuids = AssetDatabase.FindAssets("t:Model", new[] { ModelsFolder });
        int built = 0;
        for (int i = 0; i < fbxGuids.Length; i++)
        {
            string fbxPath = AssetDatabase.GUIDToAssetPath(fbxGuids[i]);
            if (!fbxPath.EndsWith(".fbx"))
                continue;
            string name = Path.GetFileNameWithoutExtension(fbxPath);
            string prefabPath = PrefabFolder + "/" + name + ".prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null)
                continue;
            if (TryBuildPrefab(fbxPath, prefabPath, name, texMap))
                built++;
        }

        if (built > 0)
            AssetDatabase.SaveAssets();
        return built;
    }

    static bool TryBuildPrefab(
        string fbxPath,
        string prefabPath,
        string name,
        Dictionary<string, string> texMap)
    {
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        if (model == null)
        {
            Debug.LogWarning("[L2WeaponPrefabBuilder] no model at " + fbxPath);
            return false;
        }

        GameObject src = Object.Instantiate(model);
        src.name = name;
        MeshFilter srcFilter = src.GetComponentInChildren<MeshFilter>();
        if (srcFilter == null || srcFilter.sharedMesh == null)
        {
            Object.DestroyImmediate(src);
            Debug.LogError("[L2WeaponPrefabBuilder] no mesh in " + fbxPath);
            return false;
        }

        Mesh weaponMesh = srcFilter.sharedMesh;

        GameObject go = new GameObject(name);
        MeshFilter mf = go.AddComponent<MeshFilter>();
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mf.sharedMesh = weaponMesh;
        // Shields (and other multi-slot weapons) ship t00;t01 — assign every submesh slot.
        Material[] builtMaterials = GetOrCreateMaterials(name, srcFilter.sharedMesh, texMap);
        if (builtMaterials == null)
        {
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(src);
            return false;
        }
        mr.sharedMaterials = builtMaterials;

        Transform srcMeshXf = srcFilter.transform;
        Transform tip = CreateMarkerChild(go.transform, WeaponSwordMarkerBake.SwordTipName);
        Transform bladeBase = CreateMarkerChild(go.transform, WeaponSwordMarkerBake.SwordBaseName);
        float referenceSpan = 0f;
        if (!TryPlaceSwordMarkers(name, go.transform, src.transform, srcMeshXf, weaponMesh, tip, bladeBase, out referenceSpan))
        {
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(src);
            return false;
        }

        float bakedSpan = Vector3.Distance(tip.localPosition, bladeBase.localPosition);
        if (!WeaponSwordMarkerBake.ValidateBakedSpan(referenceSpan, bakedSpan, out string spanError))
        {
            Debug.LogError(
                "[L2WeaponPrefabBuilder] " + prefabPath + ": " + spanError);
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(src);
            return false;
        }

        PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
        Object.DestroyImmediate(go);
        Object.DestroyImmediate(src);
        Debug.Log("[L2WeaponPrefabBuilder] " + prefabPath);
        return true;
    }

    static Transform CreateMarkerChild(Transform destRoot, string markerName)
    {
        GameObject marker = new GameObject(markerName);
        marker.transform.SetParent(destRoot, false);
        return marker.transform;
    }

    /// <summary>Infinity hero rebakes: fixed marker axes even when mesh bounds use another dominant axis.</summary>
    static readonly HashSet<string> HeroMarkerForcePositiveX = new HashSet<string>
    {
        "the_bow_of_hero_m00_wp",
    };

    static readonly HashSet<string> HeroMarkerForcePositiveY = new HashSet<string>
    {
        "the_fist_of_hero_m00_wp",
    };

    static bool TryPlaceSwordMarkers(
        string meshName,
        Transform destRoot,
        Transform srcRoot,
        Transform srcMeshXf,
        Mesh mesh,
        Transform tip,
        Transform bladeBase,
        out float referenceSpan)
    {
        referenceSpan = 0f;
        if (destRoot == null || tip == null || bladeBase == null || mesh == null)
        {
            return false;
        }

        if (WeaponSwordMarkerBake.TryResolveMarkerLocalsOnMeshRoot(
                srcRoot,
                srcMeshXf,
                mesh,
                out Vector3 tipLocal,
                out Vector3 baseLocal,
                out referenceSpan))
        {
            tip.localPosition = tipLocal;
            bladeBase.localPosition = baseLocal;
            EnsureTipFartherFromOrigin(tip, bladeBase);
            ApplyHeroMarkerAxisOverride(meshName, mesh.bounds, tip, bladeBase, ref referenceSpan);
            return true;
        }

        if (!TryBoundsMarkerLocals(meshName, mesh.bounds, out Vector3 minLocal, out Vector3 maxLocal, out referenceSpan))
        {
            return false;
        }

        tip.localPosition = minLocal;
        bladeBase.localPosition = maxLocal;
        EnsureTipFartherFromOrigin(tip, bladeBase);
        ApplyHeroMarkerAxisOverride(meshName, mesh.bounds, tip, bladeBase, ref referenceSpan);
        return true;
    }

    static bool TryBoundsMarkerLocals(
        string meshName,
        Bounds meshBounds,
        out Vector3 minLocal,
        out Vector3 maxLocal,
        out float span)
    {
        minLocal = default;
        maxLocal = default;
        span = 0f;

        if (HeroMarkerForcePositiveY.Contains(meshName))
        {
            minLocal = new Vector3(meshBounds.center.x, meshBounds.min.y, meshBounds.center.z);
            maxLocal = new Vector3(meshBounds.center.x, meshBounds.max.y, meshBounds.center.z);
            span = Vector3.Distance(minLocal, maxLocal);
            return span > 1e-6f;
        }

        if (HeroMarkerForcePositiveX.Contains(meshName))
        {
            minLocal = new Vector3(meshBounds.min.x, meshBounds.center.y, meshBounds.center.z);
            maxLocal = new Vector3(meshBounds.max.x, meshBounds.center.y, meshBounds.center.z);
            span = Vector3.Distance(minLocal, maxLocal);
            return span > 1e-6f;
        }

        return WeaponSwordMarkerBake.TryDominantAxisBoundsLocal(meshBounds, out minLocal, out maxLocal, out span);
    }

    /// <summary>Tip at the end farther from the grip origin (0,0,0), not min-X.</summary>
    static void EnsureTipFartherFromOrigin(Transform tip, Transform bladeBase)
    {
        if (tip == null || bladeBase == null)
            return;

        if (tip.localPosition.sqrMagnitude < bladeBase.localPosition.sqrMagnitude)
        {
            Vector3 t = tip.localPosition;
            tip.localPosition = bladeBase.localPosition;
            bladeBase.localPosition = t;
        }
    }

    static void ApplyHeroMarkerAxisOverride(
        string meshName,
        Bounds meshBounds,
        Transform tip,
        Transform bladeBase,
        ref float referenceSpan)
    {
        if (tip == null || bladeBase == null)
            return;

        if (HeroMarkerForcePositiveY.Contains(meshName))
        {
            tip.localPosition = new Vector3(meshBounds.center.x, meshBounds.max.y, meshBounds.center.z);
            bladeBase.localPosition = new Vector3(meshBounds.center.x, meshBounds.min.y, meshBounds.center.z);
            referenceSpan = Vector3.Distance(tip.localPosition, bladeBase.localPosition);
            return;
        }

        if (HeroMarkerForcePositiveX.Contains(meshName))
        {
            tip.localPosition = new Vector3(meshBounds.max.x, meshBounds.center.y, meshBounds.center.z);
            bladeBase.localPosition = new Vector3(meshBounds.min.x, meshBounds.center.y, meshBounds.center.z);
            referenceSpan = Vector3.Distance(tip.localPosition, bladeBase.localPosition);
        }
    }

    static Transform FindNamed(Transform root, string name) =>
        WeaponSwordMarkerBake.FindNamed(root, name);

    /// <summary>
    /// One material per mesh submesh. Slot 0 → t00, slot 1 → t01, … (Weapongrp texture={t00;t01}).
    /// </summary>
    static Material[] GetOrCreateMaterials(string meshName, Mesh mesh, Dictionary<string, string> texMap)
    {
        int count = mesh != null ? Mathf.Max(1, mesh.subMeshCount) : 1;
        var mats = new Material[count];
        for (int i = 0; i < count; i++)
        {
            mats[i] = GetOrCreateMaterial(meshName, texMap, slotIndex: i);
            if (mats[i] == null && i < count)
            {
                Debug.LogError("[L2WeaponPrefabBuilder] failed to build material slot " + i
                    + " for " + meshName + " (subMeshCount=" + count + ")");
                return null;
            }
        }
        return mats;
    }

    /// <summary>Bow arrow etcitemgrp equip textures share mesh stems but distinct tex stems (#3275).</summary>
    public static bool TryEnsureMaterialForTextureStem(string textureStem) =>
        GetOrCreateMaterialForTextureStem(textureStem, textureStem) != null;

    static Material GetOrCreateMaterial(string meshName, Dictionary<string, string> texMap, int slotIndex = 0)
    {
        string texStem = null;
        if (texMap != null)
            texMap.TryGetValue(meshName, out texStem);
        if (string.IsNullOrEmpty(texStem))
            texStem = meshName.Replace("_m00_wp", "_t00_wp").Replace("_m00_sh", "_t00_sh").Replace("_m00", "_t00");
        if (slotIndex > 0)
        {
            texStem = PromoteTextureSlot(texStem, slotIndex);
            string t01Png = TexFolder + "/" + texStem + ".png";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(t01Png) == null)
            {
                Debug.LogError("[L2WeaponPrefabBuilder] missing secondary weapon/shield texture for "
                    + meshName + " slot " + slotIndex + " expected " + t01Png);
                return null;
            }
        }

        return GetOrCreateMaterialForTextureStem(texStem, meshName);
    }

    static Material GetOrCreateMaterialForTextureStem(string texStem, string meshNameForLog)
    {
        string matPath = MatFolder + "/" + texStem + ".mat";
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (existing != null)
            return existing;

        if (!AssetDatabase.IsValidFolder(MatFolder))
            AssetDatabase.CreateFolder(TexFolder, "Materials");

        // Shield alpha is a hole. Weapon alpha is the specularity mask, added as Shine0.
        bool shield = texStem.EndsWith("_sh");
        Material mat = new Material(Shader.Find(shield
            ? "L2/World/ActorModulate2X"
            : "L2/World/ActorEnvSpecular"));
        mat.name = texStem;

        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexFolder + "/" + texStem + ".png");
        if (tex == null)
        {
            Debug.LogError("[L2WeaponPrefabBuilder] missing weapon texture for " + meshNameForLog
                + " expected " + TexFolder + "/" + texStem + ".png");
            return null;
        }

        mat.SetTexture("_BaseMap", tex);
        mat.SetTexture("_MainTex", tex);
        if (!shield)
            mat.SetTexture("_SpecMask", tex);

        if (!shield)
        {
            Texture2D env = AssetDatabase.LoadAssetAtPath<Texture2D>(
                "Assets/Resources/Data/SysTextures/CubeMaps/Shine0.png");
            if (env != null)
                mat.SetTexture("_EnvMap", env);
            // Most weapon PNGs carry the coverage mask in alpha (255 across the whole UV
            // island, 0 on the padding) or no alpha at all. Feeding either to the
            // specularity mask makes the entire weapon add the full Shine0 reflection,
            // which reads as a mirror instead of the few polished edges Interlude
            // highlights. Only a texture with a real alpha ramp is a specularity mask;
            // everything else must use the luma fallback, which picks out bright metal.
            bool opaqueSpecularShader = L2ActorMaterialSetup.IsOriginalOpaqueSpecularShader(texStem);
            bool hasSpecularRamp = TextureHasSpecularRamp(tex);
            if (opaqueSpecularShader && tex != null && tex.isReadable && !hasSpecularRamp)
            {
                Debug.LogError("[WeaponMaterial] opaque SpecularityMask weapon texture '" + texStem
                    + "' has no graded specular alpha (likely exported from *_ori DXT1 or RGB without alpha)");
            }
            mat.SetFloat("_SpecFromAlpha", (opaqueSpecularShader || hasSpecularRamp) ? 1f : 0f);
            mat.SetFloat("_ActorAlpha", 1f);
        }

        if (L2WeaponShieldMaterial.TryGetWeaponTwoSidedFlag(texStem, out bool weaponTwoSided))
        {
            L2TwoSidedMaterials.Apply(mat, weaponTwoSided, texStem);
        }
        else if (!L2TwoSidedMaterials.TryGetProps(texStem, out _))
        {
            Debug.LogError("[TwoSided] weapon material " + texStem
                + " props missing; original TwoSided flag unknown (LineageWeapons material build)");
        }
        else
        {
            L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(texStem, L2TwoSidedMaterials.Props);
            L2TwoSidedMaterials.Apply(mat, eval.TwoSided, texStem);
        }

        // A weapon PNG stores the coverage mask in alpha: 255 on the island, 0 on the
        // black padding, and the mesh UVs of the padding triangles sit outside every
        // island. Without the clip the padding draws as flat black, which is the band
        // and the loose diamonds around a dagger. AlphaRef 128 matches the mask.
        // Opaque UE2 SpecularityMask shaders (e.g. claymore_t00_wp) store sharp specular masks
        // in DXT3 alpha — never alpha-clip them even if the alpha distribution looks binary (#2499).
        if (!shield && !L2ActorMaterialSetup.IsOriginalOpaqueSpecularShader(texStem) && TextureHasCoverageAlpha(tex))
        {
            mat.SetFloat("_AlphaClip", 1f);
            mat.SetFloat("_Cutoff", 0.498039216f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.SetOverrideTag("RenderType", "TransparentCutout");
            mat.renderQueue = 2450;
        }

        if (shield)
            L2WeaponShieldMaterial.ApplyCutout(mat, texStem);

        AssetDatabase.CreateAsset(mat, matPath);
        return mat;
    }

    /// <summary>arcana_mace_t00_wp → arcana_mace_t01_wp; imperial_…_t00_sh → …_t01_sh.</summary>
    static string PromoteTextureSlot(string t00Stem, int slotIndex)
    {
        string marker = "_t00_";
        int at = t00Stem.IndexOf(marker, System.StringComparison.Ordinal);
        if (at < 0)
            return t00Stem + "_t" + slotIndex.ToString("00");
        return t00Stem.Substring(0, at) + "_t" + slotIndex.ToString("00") + "_" + t00Stem.Substring(at + marker.Length);
    }

    /// <summary>RGBA weapon PNG keeps the specularity mask in alpha. RGB export dropped it.</summary>
    /// <summary>True when the alpha channel is a real ramp, not coverage or a constant.</summary>
    static bool TextureHasSpecularRamp(Texture2D tex)
    {
        if (tex == null || !tex.isReadable)
            return false;
        Color32[] pixels = tex.GetPixels32();
        int partial = 0;
        int solid = 0;
        int clear = 0;
        for (int i = 0; i < pixels.Length; i++)
        {
            byte a = pixels[i].a;
            if (a == 0) clear++;
            else if (a == 255) solid++;
            else partial++;
        }
        // Nothing graded means no specularity mask: a missing alpha is 255 everywhere and
        // a coverage mask is 0/255 only. A real ramp always leaves partial values, with or
        // without fully opaque pixels.
        if (partial == 0)
            return false;
        return partial > (clear + solid) / 1000;
    }

    static bool PngHasAlpha(string assetPath)
    {
        string full = Path.GetFullPath(assetPath);
        if (!File.Exists(full))
            return false;
        byte[] head = new byte[32];
        using (FileStream stream = File.OpenRead(full))
        {
            if (stream.Read(head, 0, head.Length) < 26)
                return false;
        }
        return head[25] == 4 || head[25] == 6;
    }

    /// <summary>
    /// True when alpha is a coverage mask rather than a specularity ramp: the padding is
    /// fully transparent, nothing sits between the two values, and the islands are solid.
    /// Those textures must be alpha-clipped, the soft ones must not be.
    /// </summary>
    static bool TextureHasCoverageAlpha(Texture2D tex)
    {
        if (tex == null || !tex.isReadable)
            return false;
        Color32[] pixels = tex.GetPixels32();
        int transparent = 0;
        int partial = 0;
        int solid = 0;
        for (int i = 0; i < pixels.Length; i++)
        {
            byte a = pixels[i].a;
            if (a == 0)
                transparent++;
            else if (a == 255)
                solid++;
            else
                partial++;
        }
        if (transparent == 0 || solid == 0)
            return false;
        return partial <= (transparent + solid) / 50;
    }

    /// <inheritdoc cref="L2WeaponShieldMaterial.TryGetWeaponTwoSidedFlag"/>
    public static bool TryGetWeaponTwoSidedFlag(string materialName, out bool twoSided) =>
        L2WeaponShieldMaterial.TryGetWeaponTwoSidedFlag(materialName, out twoSided);

    static Dictionary<string, string> LoadTexMap()
    {
        var map = new Dictionary<string, string>();
        for (int i = 0; i < TexMapPaths.Length; i++)
        {
            string full = Path.GetFullPath(TexMapPaths[i]);
            if (!File.Exists(full))
                continue;
            foreach (string raw in File.ReadAllLines(full))
            {
                string line = raw.Trim();
                if (string.IsNullOrEmpty(line) || line.StartsWith("#"))
                    continue;
                string[] parts = line.Split('\t');
                if (parts.Length < 2)
                    continue;
                map[parts[0].Trim()] = parts[1].Trim();
            }
        }
        return map;
    }
}
#endif
