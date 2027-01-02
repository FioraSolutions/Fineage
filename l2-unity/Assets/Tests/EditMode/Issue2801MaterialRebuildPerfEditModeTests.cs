using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>Perf / ReLogin regressions for #2801: TwoSided props index and UE2 material runtime rebuild.</summary>
public sealed class Issue2801MaterialRebuildPerfEditModeTests
{
    const BindingFlags StaticFlags = BindingFlags.NonPublic | BindingFlags.Static;
    const string UniqueShaderName = "__issue2801_unique_shader__";
    const string AmbiguousShaderName = "__issue2801_ambiguous_shader__";

    static Type SourceType => typeof(L2TwoSidedMaterials).GetNestedType("Source", StaticFlags);

    static object CreateSource(string package, string name, string kind = "Shader")
    {
        var source = Activator.CreateInstance(SourceType, true);
        SourceType.GetField("Package").SetValue(source, package);
        SourceType.GetField("Name").SetValue(source, name);
        SourceType.GetField("Kind").SetValue(source, kind);
        SourceType.GetField("Group").SetValue(source, "");
        SourceType.GetField("Root").SetValue(source, "Data/Textures");
        SourceType.GetField("ResourcePath").SetValue(source, "Data/Textures/" + package + "/Shader/" + name);
        SourceType.GetField("Body").SetValue(source, "TwoSided = false\n");
        SourceType.GetField("Flag").SetValue(source, false);
        return source;
    }

    static IList SourcesList =>
        (IList)typeof(L2TwoSidedMaterials).GetField("_sources", StaticFlags).GetValue(null);

    static void AppendSource(object source)
    {
        SourcesList.Add(source);
        L2TwoSidedMaterials.InvalidateDerivedCaches();
    }

    [Test]
    public void TryGetPropsIndexPackage_uses_shader_short_name_index_with_old_semantics()
    {
        L2TwoSidedMaterials.EnsureLoaded();
        var injected = new List<object>();
        try
        {
            Assert.IsFalse(L2TwoSidedMaterials.TryGetPropsIndexPackage(null, null, out _));
            Assert.IsFalse(L2TwoSidedMaterials.TryGetPropsIndexPackage(null, "", out _));

            var unique = CreateSource("PkgUnique2801", UniqueShaderName);
            injected.Add(unique);
            AppendSource(unique);
            Assert.IsTrue(L2TwoSidedMaterials.TryGetPropsIndexPackage(null, UniqueShaderName, out string pkg));
            Assert.AreEqual("PkgUnique2801", pkg);

            var firstAmb = CreateSource("PkgAmbA2801", AmbiguousShaderName);
            var secondAmb = CreateSource("PkgAmbB2801", AmbiguousShaderName);
            injected.Add(firstAmb);
            injected.Add(secondAmb);
            AppendSource(firstAmb);
            AppendSource(secondAmb);
            Assert.IsFalse(L2TwoSidedMaterials.TryGetPropsIndexPackage(null, AmbiguousShaderName, out _));

            var samePkgFirst = CreateSource("PkgSame2801", AmbiguousShaderName + "_samepkg");
            var samePkgSecond = CreateSource("PkgSame2801", AmbiguousShaderName + "_samepkg");
            injected.Add(samePkgFirst);
            injected.Add(samePkgSecond);
            AppendSource(samePkgFirst);
            AppendSource(samePkgSecond);
            Assert.IsFalse(L2TwoSidedMaterials.TryGetPropsIndexPackage(null, AmbiguousShaderName + "_samepkg", out _));

            Assert.IsTrue(L2TwoSidedMaterials.TryGetPropsIndexPackage(null, "qa002_fb", out string fbPkg));
            Assert.AreEqual("quest_worldcamp_t", fbPkg?.ToLowerInvariant());

            L2TwoSidedMaterials.EnsureLoaded();
            Assert.IsTrue(L2TwoSidedMaterials.TryGetPackageChainProps("FX_E_T", "de_fire_glow_shader",
                out IReadOnlyDictionary<string, string> propsA));
            Assert.IsTrue(L2TwoSidedMaterials.TryGetPackageChainProps("FX_E_T", "de_fire_glow_shader",
                out IReadOnlyDictionary<string, string> propsB));
            Assert.AreSame(propsA, propsB, "PropsForPackage must return the same cached dictionary instance");
        }
        finally
        {
            for (int i = 0; i < injected.Count; i++)
                SourcesList.Remove(injected[i]);
            L2TwoSidedMaterials.InvalidateDerivedCaches();
        }
    }

    [Test]
    public void Rebuild_twice_preserves_driven_instances_and_reuses_owned_materials()
    {
        Material asset = Resources.Load<Material>("Data/Textures/FX_E_T/Materials/de_fire_glow_shader");
        Assert.IsNotNull(asset, "de_fire_glow_shader.mat missing");
        var sharedSource = new Material(asset) { name = asset.name };

        var root = new GameObject("Issue2801RuntimeRoot");
        var runtime = root.AddComponent<L2Ue2MaterialRuntime>();
        var a = new GameObject("RendererA");
        var b = new GameObject("RendererB");
        a.transform.SetParent(root.transform, false);
        b.transform.SetParent(root.transform, false);
        a.AddComponent<MeshFilter>();
        b.AddComponent<MeshFilter>();
        var ra = a.AddComponent<MeshRenderer>();
        var rb = b.AddComponent<MeshRenderer>();
        ra.sharedMaterial = sharedSource;
        rb.sharedMaterial = sharedSource;

        FieldInfo drivenField = typeof(L2Ue2MaterialRuntime).GetField(
            "_driven", BindingFlags.NonPublic | BindingFlags.Instance);
        FieldInfo instancesField = typeof(L2Ue2MaterialRuntime).GetField("s_instances", StaticFlags);
        FieldInfo ownedField = typeof(L2Ue2MaterialRuntime).GetField("s_sourceByOwned", StaticFlags);
        var instances = (Dictionary<int, Material>)instancesField.GetValue(null);
        var owned = (Dictionary<int, Material>)ownedField.GetValue(null);

        try
        {
            runtime.Rebuild();
            Array driven1 = (Array)drivenField.GetValue(runtime);
            Assert.Greater(driven1.Length, 0, "first Rebuild must drive at least one animated chain material");
            Material instA1 = ra.sharedMaterial;
            Material instB1 = rb.sharedMaterial;
            Assert.AreSame(instA1, instB1, "two renderers must share one instanced material");
            int instanceCount1 = instances.Count;
            Assert.Greater(instanceCount1, 0);
            Assert.IsTrue(owned.ContainsKey(instA1.GetInstanceID()), "owned runtime material must map back to source");

            runtime.Rebuild();
            Array driven2 = (Array)drivenField.GetValue(runtime);
            Assert.AreEqual(driven1.Length, driven2.Length, "ReLogin Rebuild must not drop driven to zero");
            Assert.AreSame(instA1, ra.sharedMaterial);
            Assert.AreSame(instB1, rb.sharedMaterial);
            Assert.AreEqual(instanceCount1, instances.Count, "second Rebuild must not clone duplicate runtime materials");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
            UnityEngine.Object.DestroyImmediate(sharedSource);
            runtime = null;
            ResetRuntimeStatics();
        }
    }

    [Test]
    public void SubsystemRegistration_clears_static_instance_registries_without_throwing()
    {
        FieldInfo instancesField = typeof(L2Ue2MaterialRuntime).GetField("s_instances", StaticFlags);
        FieldInfo ownedField = typeof(L2Ue2MaterialRuntime).GetField("s_sourceByOwned", StaticFlags);
        MethodInfo reset = typeof(L2Ue2MaterialRuntime).GetMethod("ResetOnSubsystemRegistration", StaticFlags);
        Assert.IsNotNull(reset, "ResetOnSubsystemRegistration");

        var instances = (Dictionary<int, Material>)instancesField.GetValue(null);
        var owned = (Dictionary<int, Material>)ownedField.GetValue(null);

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        Assert.IsNotNull(shader);
        var source = new Material(shader) { name = "issue2801_src" };
        var ownedMat = new Material(source) { name = "issue2801_owned" };
        try
        {
            instances[source.GetInstanceID()] = ownedMat;
            owned[ownedMat.GetInstanceID()] = source;
            Assert.Greater(instances.Count, 0);
            Assert.Greater(owned.Count, 0);

            UnityEngine.Object.DestroyImmediate(ownedMat);
            UnityEngine.Object.DestroyImmediate(source);

            Assert.DoesNotThrow(() => reset.Invoke(null, null));
            Assert.AreEqual(0, instances.Count);
            Assert.AreEqual(0, owned.Count);
        }
        finally
        {
            ResetRuntimeStatics();
        }
    }

    static void ResetRuntimeStatics()
    {
        MethodInfo reset = typeof(L2Ue2MaterialRuntime).GetMethod("ResetOnSubsystemRegistration", StaticFlags);
        reset?.Invoke(null, null);
    }
}