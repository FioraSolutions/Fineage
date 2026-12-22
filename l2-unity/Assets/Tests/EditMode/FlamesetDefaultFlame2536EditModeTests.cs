using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2536: <c>FX_E_S.Flameset.Default_Flame01</c> brazier flames must use <c>L2/World/FlameAdd</c> and
/// <c>de_fire_glow_shader</c> must evaluate through Ue2Chain (Combiner + translucent), not baked FlameAdd.
/// </summary>
public sealed class FlamesetDefaultFlame2536EditModeTests
{
    const string DefaultFlameFinalMat =
        "Assets/Resources/Data/Textures/FX_E_T/Materials/Default_Flame_Final.mat";
    const string DeFireGlowShaderMat =
        "Assets/Resources/Data/Textures/FX_E_T/Materials/de_fire_glow_shader.mat";
    const string DeFireGlowShaderProps =
        "Assets/Resources/Data/Textures/FX_E_T/Shader/Flameset/de_fire_glow_shader.props.txt";
    const string DefaultFlame01MeshRef = "FX_E_S.Flameset.Default_Flame01";

    [Test]
    public void Default_Flame_Final_committed_mat_uses_FlameAdd_shader()
    {
        L2StaticMeshMaterialRole.ReloadForEditor();
        Assert.IsTrue(
            L2StaticMeshMaterialRole.TryGetRole("FX_E_T", "Default_Flame_Final", out string role));
        Assert.AreEqual(L2StaticMeshMaterialRole.RoleFlameAdd, role);

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(DefaultFlameFinalMat);
        Assert.IsNotNull(mat, DefaultFlameFinalMat);
        Assert.IsNotNull(mat.shader, DefaultFlameFinalMat + " shader");
        Assert.AreEqual(L2StaticMeshMaterialRole.FlameAddShaderName, mat.shader.name);
        Assert.AreEqual((int)UnityEngine.Rendering.RenderQueue.Transparent, mat.renderQueue);
        Assert.IsNotNull(mat.GetTexture("_BaseMap"), "_BaseMap");
    }

    [Test]
    public void De_fire_glow_shader_committed_mat_uses_Ue2Chain_with_combiner()
    {
        L2TwoSidedMaterials.EnsureLoaded();
        Assert.IsTrue(L2TwoSidedMaterials.TryGetPackageChainProps(
            "FX_E_T", "de_fire_glow_shader", out IReadOnlyDictionary<string, string> props));
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("FX_E_T", "de_fire_glow_shader", props);
        Assert.AreEqual(0, eval.Errors.Count, string.Join("\n", eval.Errors));
        Assert.IsTrue(L2Ue2MaterialChain.NeedsChainShader(eval));
        Assert.AreEqual(L2Ue2MaterialChain.CombineMaterial2Kind.FadeColor, eval.CombineMaterial2);
        // OB_Translucent = D3DBLEND_ONE / D3DBLEND_ONE (additive glow, not SrcAlpha/InvSrcAlpha).
        Assert.AreEqual(1, eval.SrcBlend);
        Assert.AreEqual(1, eval.DstBlend);

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(DeFireGlowShaderMat);
        Assert.IsNotNull(mat, DeFireGlowShaderMat);
        Assert.IsNotNull(mat.shader, DeFireGlowShaderMat + " shader");
        Assert.AreEqual(L2Ue2MaterialChain.ChainShaderName, mat.shader.name);
        Assert.AreNotEqual(L2StaticMeshMaterialRole.FlameAddShaderName, mat.shader.name);
        Assert.Greater(mat.GetFloat("_HasCombine"), 0.5f);
        Assert.AreEqual(1f, mat.GetFloat("_SrcBlend"), 1e-4f, "de_fire_glow_shader _SrcBlend must be One (1)");
        Assert.AreEqual(1f, mat.GetFloat("_DstBlend"), 1e-4f, "de_fire_glow_shader _DstBlend must be One (1)");
    }

    [Test]
    public void Apply_eval_Default_Flame_Final_routes_to_FlameAdd_in_memory()
    {
        L2TwoSidedMaterials.EnsureLoaded();
        Assert.IsTrue(L2TwoSidedMaterials.TryGetPackageChainProps(
            "FX_E_T", "Default_Flame_Final", out IReadOnlyDictionary<string, string> props));
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("FX_E_T", "Default_Flame_Final", props);
        Assert.AreEqual(0, eval.Errors.Count, string.Join("\n", eval.Errors));

        Shader boot = Shader.Find("Universal Render Pipeline/Lit");
        Assert.IsNotNull(boot);
        var mat = new Material(boot);
        try
        {
            L2Ue2MaterialApply.Apply(mat, eval, 0f, _ => null, "FX_E_T");
            Assert.AreEqual(L2StaticMeshMaterialRole.FlameAddShaderName, mat.shader.name);
        }
        finally
        {
            Object.DestroyImmediate(mat);
        }
    }

    [Test]
    public void Default_Flame01_renderers_across_all_maps_have_valid_Flame_and_Glow_materials()
    {
        Material flameMat = AssetDatabase.LoadAssetAtPath<Material>(DefaultFlameFinalMat);
        Material glowMat = AssetDatabase.LoadAssetAtPath<Material>(DeFireGlowShaderMat);
        Assert.IsNotNull(flameMat, DefaultFlameFinalMat);
        Assert.IsNotNull(glowMat, DeFireGlowShaderMat);
        Assert.IsNotNull(flameMat.shader, DefaultFlameFinalMat + " shader");
        Assert.IsNotNull(glowMat.shader, DeFireGlowShaderMat + " shader");

        string mapsRoot = Path.Combine(Application.dataPath, "Resources/Data/Maps");
        Assert.IsTrue(Directory.Exists(mapsRoot), "Maps root not found: " + mapsRoot);

        int checkedFlame01 = 0;
        var failures = new List<string>();

        foreach (string prefabPath in Directory.GetFiles(mapsRoot, "StaticMeshes.prefab", SearchOption.AllDirectories))
        {
            string text = File.ReadAllText(prefabPath);
            if (text.IndexOf("Flameset", System.StringComparison.OrdinalIgnoreCase) < 0
                && text.IndexOf("Default_Flame", System.StringComparison.OrdinalIgnoreCase) < 0)
                continue;

            string assetPath = "Assets" + prefabPath.Substring(Application.dataPath.Length).Replace('\\', '/');
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            Assert.IsNotNull(prefab, assetPath);

            string tile = Path.GetFileName(Path.GetDirectoryName(prefabPath));
            foreach (Transform child in prefab.transform)
            {
                string meshRef = L2StaticMeshActorRef.GetMeshRef(child.gameObject);
                bool isFlameset = meshRef.IndexOf("Flameset", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || meshRef.IndexOf("Default_Flame", System.StringComparison.OrdinalIgnoreCase) >= 0;
                if (!isFlameset)
                    continue;

                MeshRenderer renderer = child.GetComponent<MeshRenderer>();
                if (renderer == null)
                {
                    failures.Add(tile + ": " + child.name + " (" + meshRef + ") missing MeshRenderer");
                    continue;
                }

                Material[] slots = renderer.sharedMaterials;
                if (string.Equals(meshRef, DefaultFlame01MeshRef, System.StringComparison.OrdinalIgnoreCase))
                {
                    checkedFlame01++;
                    if (slots == null || slots.Length != 2 || slots[0] != flameMat || slots[1] != glowMat)
                    {
                        failures.Add(tile + ": " + child.name + " meshRef " + meshRef + " expected ["
                            + DefaultFlameFinalMat + ", " + DeFireGlowShaderMat + "] got ["
                            + DescribeMaterialSlots(slots) + "]");
                    }
                }
                else
                {
                    for (int s = 0; s < slots.Length; s++)
                    {
                        if (slots[s] == null)
                            failures.Add(tile + ": " + child.name + " (" + meshRef + ") slot " + s + " is null");
                    }
                }
            }
        }

        Assert.Greater(checkedFlame01, 1500,
            "Expected >1500 Default_Flame01 renderers across maps (via L2StaticMeshActorRef), found " + checkedFlame01);
        Assert.AreEqual(0, failures.Count,
            "Broken Flameset material slots:\n" + string.Join("\n", failures.GetRange(0, Mathf.Min(20, failures.Count))));
    }

    [Test]
    public void FlameAdd_and_Ue2Chain_shaders_use_Interlude_OB_Brighten_screen_blend_and_black_fog()
    {
        string flameShaderPath = Path.Combine(
            Application.dataPath, "Resources/Data/Shaders/World/L2FlameAdd.shader");
        string flameSource = File.ReadAllText(flameShaderPath);
        StringAssert.Contains("Blend One OneMinusSrcColor", flameSource,
            "L2FlameAdd must use OB_Brighten screen blend (One / OneMinusSrcColor), not pure additive One One");
        Assert.IsFalse(flameSource.Contains("Blend One One\n") || flameSource.Contains("Blend One One\r"),
            "L2FlameAdd must not use pure additive Blend One One (blows out flames to white over lit stone/sky)");
        StringAssert.Contains("L2_LinearFogBlack", flameSource,
            "L2FlameAdd must fade toward black in fog so distant flames do not glow through fog");
        Assert.IsFalse(flameSource.Contains("align >= 0.35"),
            "Default_Flame01 is a single flat card per slot, not a cross mesh; do not collapse on oblique angles");

        string chainShaderPath = Path.Combine(
            Application.dataPath, "Resources/Data/Shaders/World/L2Ue2Chain.shader");
        string chainSource = File.ReadAllText(chainShaderPath);
        StringAssert.Contains("L2_LinearFogBlack", chainSource,
            "L2Ue2Chain must fog additive/screen (One/One, One/OneMinusSrcColor) passes toward black");
    }

    [Test]
    public void OB_Brighten_eval_and_MoonFinal_committed_mat_use_One_OneMinusSrcColor()
    {
        L2TwoSidedMaterials.EnsureLoaded();
        Assert.IsTrue(L2TwoSidedMaterials.TryGetPackageChainProps(
            "FX_E_T", "Default_Flame_Final", out IReadOnlyDictionary<string, string> flameProps));
        L2Ue2MaterialChain.Eval flameEval = L2Ue2MaterialChain.Evaluate("FX_E_T", "Default_Flame_Final", flameProps);
        Assert.AreEqual(0, flameEval.Errors.Count, string.Join("\n", flameEval.Errors));
        Assert.AreEqual(1, flameEval.SrcBlend, "OB_Brighten SrcBlend must be One (1)");
        Assert.AreEqual(6, flameEval.DstBlend, "OB_Brighten DstBlend must be OneMinusSrcColor (6)");

        Material moon = AssetDatabase.LoadAssetAtPath<Material>(
            "Assets/Resources/Data/Textures/l2_skies/Materials/MoonFinal.mat");
        Assert.IsNotNull(moon, "MoonFinal.mat");
        Assert.AreEqual(1f, moon.GetFloat("_SrcBlend"), 1e-4f, "MoonFinal _SrcBlend must be One (1)");
        Assert.AreEqual(6f, moon.GetFloat("_DstBlend"), 1e-4f, "MoonFinal _DstBlend must be OneMinusSrcColor (6)");
    }

    static string DescribeMaterialSlots(Material[] slots)
    {
        if (slots == null || slots.Length == 0)
            return "(empty)";
        var names = new string[slots.Length];
        for (int i = 0; i < slots.Length; i++)
            names[i] = slots[i] != null ? AssetDatabase.GetAssetPath(slots[i]) : "(null)";
        return string.Join(", ", names);
    }
}