using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

/// <summary>Refs #3033 — coplanar cast layers use SortingGroup + per-renderer order, not shared-material mutation.</summary>
public sealed class ItScrollOfEscapeCa3033EditModeTests
{
    const string PrefabResourcesPath =
        "Data/Effects/imported-missing/it_scroll_of_escape_ca/it_scroll_of_escape_ca/it_scroll_of_escape_ca";

    const string EffectAssetFolder =
        "Assets/Resources/Data/Effects/imported-missing/it_scroll_of_escape_ca/it_scroll_of_escape_ca";

    const string UcAssetPath = EffectAssetFolder + "/it_scroll_of_escape_ca.uc";

    [Test]
    public void Play_apply_sorting_group_and_monotonic_per_renderer_order_by_uc_emitter_index()
    {
        GameObject prefab = Resources.Load<GameObject>(PrefabResourcesPath);
        Assert.IsNotNull(prefab, "Resources/" + PrefabResourcesPath);

        var materialsBefore = SnapshotSharedMaterialInstances(prefab);

        GameObject instance = Object.Instantiate(prefab);
        var particle = instance.GetComponent<L2Particle>();
        Assert.IsNotNull(particle);

        particle.Play();

        SortingGroup group = instance.GetComponent<SortingGroup>();
        Assert.IsNotNull(group, "SortingGroup on effect root");

        EffectPart[] parts = particle.GetParticleGroupsInAuthoringOrder();
        Assert.GreaterOrEqual(parts.Length, 4, "it_scroll_of_escape_ca UC emitters");

        var orders = new List<int>();
        for (int i = 0; i < parts.Length; i++)
        {
            int expected = i * L2FxEmitterIndexDrawOrder.SortingStride;
            Renderer[] renderers = parts[i].GetComponentsInChildren<Renderer>(true);
            Assert.IsNotEmpty(renderers, parts[i].name + " renderers");
            for (int r = 0; r < renderers.Length; r++)
            {
                Assert.AreEqual(expected, renderers[r].sortingOrder, parts[i].name + " sortingOrder");
                orders.Add(renderers[r].sortingOrder);
            }
        }

        for (int i = 1; i < orders.Count; i++)
        {
            Assert.GreaterOrEqual(orders[i], orders[i - 1], "non-decreasing per-emitter renderer order");
        }

        var materialsAfter = SnapshotSharedMaterialInstances(instance);
        AssertSharedMaterialsUnchanged(materialsBefore, materialsAfter);

        Object.DestroyImmediate(instance);
    }

    [Test]
    public void Coplanar_star_layers_use_unlit_mesh_shader_with_uc_blend_and_no_depth_write()
    {
        Assert.IsTrue(
            L2EffectUcEmitterParser.TryParseFileInfo(UcAssetPath, out UcFileInfo info, out string err),
            err);

        UcEmitterDefinition darkMatter = info.Emitters.Find(e => e.EmitterName == "MeshEmitter0");
        UcEmitterDefinition mc = info.Emitters.Find(e => e.EmitterName == "MeshEmitter1");
        Assert.IsNotNull(darkMatter, "DarkMatter MeshEmitter0");
        Assert.IsNotNull(mc, "MC MeshEmitter1");

        string meshEmitterShader = L2EffectGeneratorMaterialConfigurator.MeshShaderName;
        Assert.AreEqual(
            meshEmitterShader,
            Shader.Find(meshEmitterShader).name,
            "L2/Effects/MeshEmitter must resolve");

        CompareCommittedMaterialToConfigurator(
            EffectAssetFolder + "/MeshEmitter0.mat",
            info,
            darkMatter,
            meshEmitterShader,
            BlendMode.SrcAlpha,
            BlendMode.OneMinusSrcAlpha,
            cullOff: true,
            colorFadeAlphaBlend: true);

        CompareCommittedMaterialToConfigurator(
            EffectAssetFolder + "/MeshEmitter1.mat",
            info,
            mc,
            meshEmitterShader,
            BlendMode.One,
            BlendMode.One,
            cullOff: true,
            colorFadeAlphaBlend: false);
    }

    [Test]
    public void DarkMatter_mesh_emitter_sorts_before_MC_mesh_emitter()
    {
        GameObject prefab = Resources.Load<GameObject>(PrefabResourcesPath);
        GameObject instance = Object.Instantiate(prefab);
        var particle = instance.GetComponent<L2Particle>();
        particle.Play();

        int darkMatterOrder = MinSortingOrderUnder(instance.transform, "MeshEmitter0");
        int mcOrder = MinSortingOrderUnder(instance.transform, "MeshEmitter1");
        Assert.Less(darkMatterOrder, mcOrder, "DarkMatter (MeshEmitter0) must paint under MC (MeshEmitter1)");

        Object.DestroyImmediate(instance);
    }

    static int MinSortingOrderUnder(Transform root, string emitterName)
    {
        Transform t = FindChildRecursive(root, emitterName);
        Assert.IsNotNull(t, emitterName);
        Renderer[] renderers = t.GetComponentsInChildren<Renderer>(true);
        Assert.IsNotEmpty(renderers);
        int min = renderers[0].sortingOrder;
        for (int i = 1; i < renderers.Length; i++)
        {
            min = Mathf.Min(min, renderers[i].sortingOrder);
        }

        return min;
    }

    static Transform FindChildRecursive(Transform root, string name)
    {
        if (root.name == name)
        {
            return root;
        }

        for (int i = 0; i < root.childCount; i++)
        {
            Transform nested = FindChildRecursive(root.GetChild(i), name);
            if (nested != null)
            {
                return nested;
            }
        }

        return null;
    }

    static Dictionary<string, Material> SnapshotSharedMaterialInstances(GameObject root)
    {
        var map = new Dictionary<string, Material>();
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Material[] mats = renderers[i].sharedMaterials;
            if (mats == null)
            {
                continue;
            }

            for (int m = 0; m < mats.Length; m++)
            {
                Material mat = mats[m];
                if (mat == null)
                {
                    continue;
                }

                string key = renderers[i].transform.GetHierarchyPath() + "#" + m;
                map[key] = mat;
            }
        }

        return map;
    }

    static void CompareCommittedMaterialToConfigurator(
        string matAssetPath,
        UcFileInfo info,
        UcEmitterDefinition emitter,
        string expectedShaderName,
        BlendMode expectedSrc,
        BlendMode expectedDst,
        bool cullOff,
        bool colorFadeAlphaBlend)
    {
        Material committed = AssetDatabase.LoadAssetAtPath<Material>(matAssetPath);
        Assert.IsNotNull(committed, matAssetPath);
        Assert.IsNotNull(committed.shader, matAssetPath + " shader");
        Assert.AreEqual(expectedShaderName, committed.shader.name, matAssetPath + " shader");

        Material expected = BakeConfiguratorMaterial(info, emitter);
        Assert.IsNotNull(expected, "Configure for " + matAssetPath);
        try
        {
            Assert.AreEqual(
                (float)expectedSrc,
                committed.GetFloat("_SrcBlend"),
                1e-4f,
                matAssetPath + " _SrcBlend");
            Assert.AreEqual(
                (float)expectedDst,
                committed.GetFloat("_DstBlend"),
                1e-4f,
                matAssetPath + " _DstBlend");
            Assert.AreEqual(0f, committed.GetFloat("_ZWrite"), 1e-4f, matAssetPath + " _ZWrite");
            float expectedCull = cullOff ? (float)CullMode.Off : (float)CullMode.Back;
            Assert.AreEqual(expectedCull, committed.GetFloat("_Cull"), 1e-4f, matAssetPath + " _Cull");

            if (committed.HasProperty("_ColorFadeAlphaBlend"))
            {
                Assert.AreEqual(
                    colorFadeAlphaBlend ? 1f : 0f,
                    committed.GetFloat("_ColorFadeAlphaBlend"),
                    1e-4f,
                    matAssetPath + " _ColorFadeAlphaBlend");
            }

            Assert.AreEqual(
                expected.GetFloat("_SrcBlend"),
                committed.GetFloat("_SrcBlend"),
                1e-4f,
                matAssetPath + " vs Configure _SrcBlend");
            Assert.AreEqual(
                expected.GetFloat("_DstBlend"),
                committed.GetFloat("_DstBlend"),
                1e-4f,
                matAssetPath + " vs Configure _DstBlend");
        }
        finally
        {
            Object.DestroyImmediate(expected);
        }
    }

    static Material BakeConfiguratorMaterial(UcFileInfo info, UcEmitterDefinition emitter)
    {
        Shader shader = L2EffectGeneratorMaterialConfigurator.ResolveShader(emitter.ClassName);
        if (shader == null)
        {
            return null;
        }

        var mat = new Material(shader);
        bool prevIgnoreLogs = LogAssert.ignoreFailingMessages;
        LogAssert.ignoreFailingMessages = true;
        try
        {
            L2EffectGeneratorMaterialConfigurator.Configure(
                mat,
                emitter,
                null,
                Texture2D.whiteTexture,
                effectClassName: info.ClassName,
                extendsClass: info.ExtendsClass,
                meshSlotIndex: 0);
        }
        finally
        {
            LogAssert.ignoreFailingMessages = prevIgnoreLogs;
        }

        return mat;
    }

    static void AssertSharedMaterialsUnchanged(
        Dictionary<string, Material> before,
        Dictionary<string, Material> after)
    {
        foreach (var kv in before)
        {
            Assert.IsTrue(after.TryGetValue(kv.Key, out Material matAfter), kv.Key);
            Assert.AreSame(kv.Value, matAfter, "sharedMaterial instance must not be replaced for " + kv.Key);
        }
    }
}

static class TransformHierarchyPathExtensions
{
    public static string GetHierarchyPath(this Transform t)
    {
        if (t.parent == null)
        {
            return t.name;
        }

        return t.parent.GetHierarchyPath() + "/" + t.name;
    }
}