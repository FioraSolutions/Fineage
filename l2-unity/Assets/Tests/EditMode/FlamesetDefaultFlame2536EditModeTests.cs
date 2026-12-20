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
        Assert.AreEqual(5, eval.SrcBlend);
        Assert.AreEqual(10, eval.DstBlend);

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(DeFireGlowShaderMat);
        Assert.IsNotNull(mat, DeFireGlowShaderMat);
        Assert.IsNotNull(mat.shader, DeFireGlowShaderMat + " shader");
        Assert.AreEqual(L2Ue2MaterialChain.ChainShaderName, mat.shader.name);
        Assert.AreNotEqual(L2StaticMeshMaterialRole.FlameAddShaderName, mat.shader.name);
        Assert.Greater(mat.GetFloat("_HasCombine"), 0.5f);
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
        string flameGuid = AssetDatabase.AssetPathToGUID(DefaultFlameFinalMat);
        string glowGuid = AssetDatabase.AssetPathToGUID(DeFireGlowShaderMat);
        Assert.IsFalse(string.IsNullOrEmpty(flameGuid), "Missing GUID for " + DefaultFlameFinalMat);
        Assert.IsFalse(string.IsNullOrEmpty(glowGuid), "Missing GUID for " + DeFireGlowShaderMat);

        Material flameMat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(flameGuid));
        Material glowMat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(glowGuid));
        Assert.IsNotNull(flameMat, "Flame material failed to load via GUID " + flameGuid);
        Assert.IsNotNull(glowMat, "Glow material failed to load via GUID " + glowGuid);
        Assert.IsNotNull(flameMat.shader, "Flame material shader is null");
        Assert.IsNotNull(glowMat.shader, "Glow material shader is null");

        string mapsRoot = Path.Combine(Application.dataPath, "Resources/Data/Maps");
        Assert.IsTrue(Directory.Exists(mapsRoot), "Maps root not found: " + mapsRoot);

        var goNameRegex = new System.Text.RegularExpressions.Regex(@"^  m_Name:[ \t]*(.*)$", System.Text.RegularExpressions.RegexOptions.Multiline);
        var compRegex = new System.Text.RegularExpressions.Regex(@"component: \{fileID: (-?\d+)\}");
        var matEntryRegex = new System.Text.RegularExpressions.Regex(@"guid:\s*([0-9a-fA-F]{32})");
        var docHeaderRegex = new System.Text.RegularExpressions.Regex(@"^(\d+) &(-?\d+)");

        int checkedFlame01 = 0;
        var failures = new List<string>();

        foreach (string prefabPath in Directory.GetFiles(mapsRoot, "StaticMeshes.prefab", SearchOption.AllDirectories))
        {
            string text = File.ReadAllText(prefabPath);
            if (text.IndexOf("Flameset", System.StringComparison.OrdinalIgnoreCase) < 0
                && text.IndexOf("Default_Flame", System.StringComparison.OrdinalIgnoreCase) < 0)
                continue;

            string[] docs = text.Split(new[] { "--- !u!" }, System.StringSplitOptions.None);
            var byId = new Dictionary<string, (string cls, string body)>(docs.Length);
            for (int i = 1; i < docs.Length; i++)
            {
                var hm = docHeaderRegex.Match(docs[i]);
                if (hm.Success)
                    byId[hm.Groups[2].Value] = (hm.Groups[1].Value, docs[i]);
            }

            string tile = Path.GetFileName(Path.GetDirectoryName(prefabPath));
            foreach (var kv in byId)
            {
                if (kv.Value.cls != "1")
                    continue;
                var nm = goNameRegex.Match(kv.Value.body);
                if (!nm.Success)
                    continue;
                string goName = nm.Groups[1].Value.Trim().Trim('\'', '"');
                if (goName.IndexOf("FX_E_S.Flameset.", System.StringComparison.OrdinalIgnoreCase) < 0
                    && goName.IndexOf("Default_Flame", System.StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                foreach (System.Text.RegularExpressions.Match cm in compRegex.Matches(kv.Value.body))
                {
                    if (!byId.TryGetValue(cm.Groups[1].Value, out var comp) || comp.cls != "23")
                        continue;

                    int matIdx = comp.body.IndexOf("m_Materials:", System.StringComparison.Ordinal);
                    if (matIdx < 0)
                    {
                        failures.Add(tile + ": " + goName + " missing m_Materials block");
                        continue;
                    }

                    var slotGuids = new List<string>();
                    using (var sr = new StringReader(comp.body.Substring(matIdx)))
                    {
                        sr.ReadLine(); // skip m_Materials:
                        string line;
                        while ((line = sr.ReadLine()) != null)
                        {
                            string trimmed = line.TrimStart();
                            if (!trimmed.StartsWith("- ", System.StringComparison.Ordinal))
                                break;
                            var gm = matEntryRegex.Match(trimmed);
                            slotGuids.Add(gm.Success ? gm.Groups[1].Value.ToLowerInvariant() : string.Empty);
                        }
                    }

                    if (goName.IndexOf("Default_Flame01", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        checkedFlame01++;
                        if (slotGuids.Count != 2
                            || !string.Equals(slotGuids[0], flameGuid, System.StringComparison.OrdinalIgnoreCase)
                            || !string.Equals(slotGuids[1], glowGuid, System.StringComparison.OrdinalIgnoreCase))
                        {
                            failures.Add(tile + ": " + goName + " expected [" + flameGuid + ", " + glowGuid
                                + "] got [" + string.Join(", ", slotGuids) + "]");
                        }
                    }
                    else
                    {
                        for (int s = 0; s < slotGuids.Count; s++)
                        {
                            string assetPath = string.IsNullOrEmpty(slotGuids[s]) ? string.Empty : AssetDatabase.GUIDToAssetPath(slotGuids[s]);
                            if (string.IsNullOrEmpty(assetPath))
                                failures.Add(tile + ": " + goName + " slot " + s + " dangling GUID '" + slotGuids[s] + "'");
                        }
                    }
                }
            }
        }

        Assert.Greater(checkedFlame01, 1500, "Expected >1500 Default_Flame01 renderers across maps, found " + checkedFlame01);
        Assert.AreEqual(0, failures.Count, "Broken Flameset material slots:\n" + string.Join("\n", failures.GetRange(0, Mathf.Min(20, failures.Count))));
    }
}
