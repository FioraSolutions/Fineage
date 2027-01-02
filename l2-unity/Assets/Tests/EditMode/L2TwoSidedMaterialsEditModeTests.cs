using System;
using System.Collections.Generic;
using System.Reflection;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class L2TwoSidedMaterialsEditModeTests
{
    static string DataRoot =>
        Path.GetFullPath(Path.Combine(Application.dataPath, "Resources", "Data"));

    static readonly string[] PropsRoots = { "Textures", "SysTextures", "StaticMeshes" };

    /// <summary>L2TwoSidedMaterials.PackageFromDataPath is internal (texture/systexture roots only, #2615).</summary>
    static string PackageFromDataPath(string dataPath)
    {
        MethodInfo method = typeof(L2TwoSidedMaterials).GetMethod(
            "PackageFromDataPath",
            BindingFlags.NonPublic | BindingFlags.Static);
        Assert.IsNotNull(method, "L2TwoSidedMaterials.PackageFromDataPath");
        return (string)method.Invoke(null, new object[] { dataPath });
    }

    [Test]
    public void EnsureLoaded_does_not_log_on_cross_package_basenames()
    {
        L2TwoSidedMaterials.EnsureLoaded();
        Assert.IsFalse(L2TwoSidedMaterials.TryGetProps("z_deco05", out _),
            "z_deco05 lives in interior_B_t and interior_aa_t; a short-name body would pick one package");
        Assert.IsTrue(L2TwoSidedMaterials.TryResolve("interior_B_t.z_deco05", out bool bFlag));
        Assert.IsTrue(bFlag);
        Assert.IsTrue(L2TwoSidedMaterials.TryResolve("interior_aa_t.z_deco05", out bool aaFlag));
        Assert.IsFalse(aaFlag);
    }

    [Test]
    public void Urp_lit_default_name_is_not_missing_l2_props()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        Assert.IsNotNull(shader, "URP Lit shader missing");
        var mat = new Material(shader);
        mat.SetFloat("_Cull", 2f);
        L2TwoSidedMaterials.BindSharedMaterial(mat, logIfPropsMissing: true, "weapon attach");
        Assert.AreEqual(2f, mat.GetFloat("_Cull"), 0.01f);
        UnityEngine.Object.DestroyImmediate(mat);
    }

    [Test]
    public void Package_qualified_name_selects_the_owning_package_flag()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        Assert.IsNotNull(shader, "URP Lit shader missing");

        var fromB = new Material(shader) { name = "interior_B_t.z_deco05" };
        fromB.SetFloat("_Cull", 2f);
        L2TwoSidedMaterials.BindSharedMaterial(fromB, logIfPropsMissing: true, "test");
        Assert.AreEqual(L2TwoSidedMaterials.CullOff, fromB.GetFloat("_Cull"), 0.01f);

        var fromAa = new Material(shader) { name = "interior_aa_t.z_deco05" };
        fromAa.SetFloat("_Cull", 0f);
        L2TwoSidedMaterials.BindSharedMaterial(fromAa, logIfPropsMissing: true, "test");
        Assert.AreEqual(L2TwoSidedMaterials.CullBack, fromAa.GetFloat("_Cull"), 0.01f);

        UnityEngine.Object.DestroyImmediate(fromB);
        UnityEngine.Object.DestroyImmediate(fromAa);
    }

    [Test]
    public void Diffuse_texture_selects_the_owning_package_flag()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        Assert.IsNotNull(shader, "URP Lit shader missing");

        var texB = new Texture2D(1, 1) { name = "interior_B_deco05" };
        var fromB = new Material(shader) { name = "z_deco05" };
        fromB.SetFloat("_Cull", 2f);
        fromB.SetTexture("_BaseMap", texB);
        fromB.SetTexture("_MainTex", texB);
        L2TwoSidedMaterials.BindSharedMaterial(fromB, logIfPropsMissing: true, "test");
        Assert.AreEqual(L2TwoSidedMaterials.CullOff, fromB.GetFloat("_Cull"), 0.01f);

        var texAa = new Texture2D(1, 1) { name = "interior_Aa_deco05" };
        var fromAa = new Material(shader) { name = "z_deco05" };
        fromAa.SetFloat("_Cull", 0f);
        fromAa.SetTexture("_BaseMap", texAa);
        fromAa.SetTexture("_MainTex", texAa);
        L2TwoSidedMaterials.BindSharedMaterial(fromAa, logIfPropsMissing: true, "test");
        Assert.AreEqual(L2TwoSidedMaterials.CullBack, fromAa.GetFloat("_Cull"), 0.01f);

        UnityEngine.Object.DestroyImmediate(fromB);
        UnityEngine.Object.DestroyImmediate(fromAa);
        UnityEngine.Object.DestroyImmediate(texB);
        UnityEngine.Object.DestroyImmediate(texAa);
    }

    [Test]
    public void Unresolvable_cross_package_name_logs_both_source_paths()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        Assert.IsNotNull(shader, "URP Lit shader missing");
        var mat = new Material(shader) { name = "z_deco05" };
        mat.SetFloat("_Cull", 2f);
        LogAssert.Expect(
            LogType.Error,
            new Regex(
                @"material z_deco05 unresolvable; TwoSided flag disagrees across packages:"
                + @"(?=.*Data/Textures/interior_B_t/Shader/z_deco05\.props\.txt TwoSided=true)"
                + @"(?=.*Data/Textures/interior_aa_t/Shader/z_deco05\.props\.txt TwoSided=false)",
                RegexOptions.Singleline));
        L2TwoSidedMaterials.BindSharedMaterial(mat, logIfPropsMissing: true, "test");
        Assert.AreEqual(2f, mat.GetFloat("_Cull"), 0.01f);
        UnityEngine.Object.DestroyImmediate(mat);
    }

    [Test]
    public void Props_index_matches_every_props_file_under_the_three_roots()
    {
        Assert.IsTrue(Directory.Exists(DataRoot), DataRoot);
        var onDisk = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < PropsRoots.Length; i++)
        {
            string root = Path.Combine(DataRoot, PropsRoots[i]);
            if (!Directory.Exists(root))
                continue;
            foreach (string file in Directory.EnumerateFiles(root, "*.props.txt", SearchOption.AllDirectories))
            {
                string rel = file.Substring(DataRoot.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                    .Replace('\\', '/');
                onDisk.Add("Data/" + rel);
            }
        }

        string indexPath = Path.Combine(Application.streamingAssetsPath, L2TwoSidedMaterials.PropsIndexRelative);
        Assert.IsTrue(File.Exists(indexPath), "props index missing " + indexPath);
        var inIndex = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        string[] lines = File.ReadAllLines(indexPath);
        for (int i = 0; i < lines.Length; i++)
        {
            if (i == 0 && lines[i].StartsWith("package\t", System.StringComparison.Ordinal))
                continue;
            if (string.IsNullOrEmpty(lines[i]))
                continue;
            string[] cells = lines[i].Split('\t');
            Assert.GreaterOrEqual(cells.Length, 6, "unparseable index line " + (i + 1));
            inIndex.Add(cells[5] + ".txt");
        }

        var missing = new List<string>();
        foreach (string path in onDisk)
        {
            if (!inIndex.Contains(path))
                missing.Add(path);
        }
        var extra = new List<string>();
        foreach (string path in inIndex)
        {
            if (!onDisk.Contains(path))
                extra.Add(path);
        }
        missing.Sort();
        extra.Sort();
        Assert.AreEqual(0, missing.Count + extra.Count,
            "ue2-props-index.tsv is stale. Missing from index (" + missing.Count + "): "
            + string.Join(", ", missing)
            + " Extra in index (" + extra.Count + "): "
            + string.Join(", ", extra));
    }

    [Test]
    public void Lobby_de_fire_glow_shader_resolves_group_qualified_FadeColor0()
    {
        L2TwoSidedMaterials.EnsureLoaded();
        Assert.IsTrue(
            L2TwoSidedMaterials.TryGetPackageChainProps("FX_E_T", "de_fire_glow_shader",
                out IReadOnlyDictionary<string, string> props),
            "FX_E_T de_fire_glow_shader props missing from ue2-props-index.tsv");
        Assert.IsTrue(props.ContainsKey("FX_E_T.Flameset.FadeColor0"),
            "FadeColor0 is FX_E_T.Flameset.FadeColor0 in FX_E_T.utx (outer Flameset); index group must be Flameset");

        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("FX_E_T", "de_fire_glow_shader", props);
        Assert.AreEqual(0, eval.Errors.Count, string.Join("\n", eval.Errors));
        Assert.AreEqual(L2Ue2MaterialChain.CombineMaterial2Kind.FadeColor, eval.CombineMaterial2);

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        Assert.IsNotNull(shader, "URP Lit shader missing");
        var mat = new Material(shader) { name = "de_fire_glow_shader" };
        Assert.DoesNotThrow(() => L2TwoSidedMaterials.BindSharedMaterial(mat, logIfPropsMissing: false, "map tile l2_lobby"));
        Assert.IsTrue(L2TwoSidedMaterials.TryResolve(mat, out _));
        UnityEngine.Object.DestroyImmediate(mat);
    }

    [Test]
    public void Group_qualified_FadeColor0_from_another_package_does_not_resolve_FX_E_T()
    {
        L2TwoSidedMaterials.EnsureLoaded();
        Assert.IsTrue(L2TwoSidedMaterials.TryGetPackageChainProps("FX_E_T", "de_fire_glow_shader",
            out IReadOnlyDictionary<string, string> props));
        var wrong = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (KeyValuePair<string, string> pair in props)
            wrong.Add(pair.Key, pair.Value);
        // The chain resolves the combiner by its group-qualified key
        // (FX_E_T.Flameset.de_fire_glow_s), so rewrite the FadeColor0 reference in every entry.
        const string ownRef = "FadeColor'FX_E_T.Flameset.FadeColor0'";
        int rewritten = 0;
        foreach (string key in new List<string>(wrong.Keys))
        {
            if (wrong[key] != null && wrong[key].Contains(ownRef))
            {
                wrong[key] = wrong[key].Replace(ownRef, "FadeColor'OtherPkg.Flameset.FadeColor0'");
                rewritten++;
            }
        }
        Assert.Greater(rewritten, 0, "de_fire_glow_s must reference FX_E_T.Flameset.FadeColor0");
        foreach (KeyValuePair<string, string> pair in wrong)
            Assert.IsFalse(pair.Value != null && pair.Value.Contains(ownRef), pair.Key);
        StringAssert.Contains("OtherPkg.Flameset.FadeColor0", wrong["FX_E_T.Flameset.de_fire_glow_s"]);
        LogAssert.Expect(LogType.Error, new Regex(
            @"\[Ue2Material\] material de_fire_glow_shader op FadeColor 'OtherPkg\.Flameset\.FadeColor0' missing props"));
        Assert.Throws<InvalidOperationException>(
            () => L2Ue2MaterialChain.Evaluate("FX_E_T", "de_fire_glow_shader", wrong),
            "a FadeColor in another package must not resolve to FX_E_T.Flameset.FadeColor0");
    }

    [Test]
    public void Broken_material_chain_logs_error_and_bind_continues_with_next_renderer()
    {
        // Recreate the login failure: the group-qualified FadeColor0 key is absent, so
        // evaluating de_fire_glow_shader throws inside the tile bind.
        L2TwoSidedMaterials.EnsureLoaded();
        Assert.IsTrue(L2TwoSidedMaterials.TryResolve("interior_B_t.z_deco05", out bool bFlag));
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
        object fadeSource = null;
        foreach (object candidate in (System.Collections.IEnumerable)typeof(L2TwoSidedMaterials)
                     .GetField("_sources", flags).GetValue(null))
        {
            Type t = candidate.GetType();
            if (string.Equals((string)t.GetField("Package").GetValue(candidate), "FX_E_T", StringComparison.OrdinalIgnoreCase)
                && string.Equals((string)t.GetField("Name").GetValue(candidate), "FadeColor0", StringComparison.OrdinalIgnoreCase))
                fadeSource = candidate;
        }
        Assert.IsNotNull(fadeSource, "FX_E_T FadeColor0 source");
        FieldInfo groupField = fadeSource.GetType().GetField("Group");
        Assert.AreEqual("Flameset", (string)groupField.GetValue(fadeSource));
        var byPackage = (Dictionary<string, Dictionary<string, string>>)typeof(L2TwoSidedMaterials)
            .GetField("_propsByPackage", flags).GetValue(null);
        const string fadeKey = "FX_E_T.Flameset.FadeColor0";
        Assert.IsTrue(byPackage["FX_E_T"].TryGetValue(fadeKey, out string fadeBody), fadeKey);

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        Assert.IsNotNull(shader, "URP Lit shader missing");
        var root = new GameObject("BrokenChainBindRoot");
        var broken = new Material(shader) { name = "de_fire_glow_shader" };
        var next = new Material(shader) { name = "interior_B_t.z_deco05" };
        try
        {
            // Index row as it was before the fix: FadeColor0 without its UE2 group.
            groupField.SetValue(fadeSource, "");
            byPackage["FX_E_T"].Remove(fadeKey);
            L2TwoSidedMaterials.InvalidateDerivedCaches();

            root.AddComponent<MeshRenderer>().sharedMaterial = broken;
            var child = new GameObject("Next");
            child.transform.SetParent(root.transform, false);
            child.AddComponent<MeshRenderer>().sharedMaterial = next;
            next.SetFloat("_Cull", bFlag ? L2TwoSidedMaterials.CullBack : L2TwoSidedMaterials.CullOff);

            // The chain itself reports the missing FadeColor0 props before throwing.
            LogAssert.Expect(LogType.Error, new Regex(
                @"\[Ue2Material\] material de_fire_glow_shader op FadeColor 'FX_E_T\.Flameset\.FadeColor0' missing props"));
            LogAssert.Expect(LogType.Error, new Regex(
                @"\[TwoSided\] material de_fire_glow_shader at .* UE2 chain evaluation failed: \[Ue2Material\].*FadeColor0.*\(map tile l2_lobby\)"));
            Assert.DoesNotThrow(() => L2TwoSidedMaterials.BindHierarchy(root, logIfPropsMissing: false, "map tile l2_lobby"));
            Assert.AreEqual(bFlag ? L2TwoSidedMaterials.CullOff : L2TwoSidedMaterials.CullBack, next.GetFloat("_Cull"), 0.01f,
                "renderer after the broken material must still be bound");
        }
        finally
        {
            groupField.SetValue(fadeSource, "Flameset");
            byPackage["FX_E_T"][fadeKey] = fadeBody;
            L2TwoSidedMaterials.InvalidateDerivedCaches();
            UnityEngine.Object.DestroyImmediate(root);
            UnityEngine.Object.DestroyImmediate(broken);
            UnityEngine.Object.DestroyImmediate(next);
        }
    }

    [Test]
    public void GlMainGate_FenceMaterial_IsTwoSided_AndResolvesFromStaticMeshAssetPath()
    {
        Assert.IsNull(
            PackageFromDataPath("Assets/Resources/Data/StaticMeshes/GL_V_S/Materials/Gl_C_fence_m.mat"),
            "StaticMeshes/<meshPkg> is a mesh package, not a UE2 texture/shader props package");
        Assert.AreEqual(
            "gl_v_t",
            PackageFromDataPath("Assets/Resources/Data/Textures/gl_v_t/Materials/Gl_C_fence_m.mat"));

        Material mat = Resources.Load<Material>("Data/StaticMeshes/GL_V_S/Materials/Gl_C_fence_m");
        Assert.IsNotNull(mat, "Missing StaticMeshes/GL_V_S/Materials/Gl_C_fence_m.mat");
        Assert.IsTrue(L2TwoSidedMaterials.TryResolve(mat, out bool twoSided),
            "Gl_C_fence_m under StaticMeshes/GL_V_S must resolve to gl_v_t Shader props");
        Assert.IsTrue(twoSided, "Gl_C_fence_m has TwoSided = true in original Interlude gl_v_t");
        Assert.AreEqual(L2TwoSidedMaterials.CullOff, mat.GetFloat("_Cull"), 0.01f,
            "GL_MainGate upper bridge fence Gl_C_fence_m must be Cull Off (_Cull = 0)");
        Assert.IsTrue(mat.doubleSidedGI, "Gl_C_fence_m must have doubleSidedGI enabled");

        Material clone = new Material(mat) { name = mat.name };
        try
        {
            clone.SetFloat("_Cull", L2TwoSidedMaterials.CullBack);
            clone.doubleSidedGI = false;
            L2TwoSidedMaterials.BindSharedMaterial(clone, logIfPropsMissing: true, "test #2615");
            Assert.AreEqual(L2TwoSidedMaterials.CullOff, clone.GetFloat("_Cull"), 0.01f);
            Assert.IsTrue(clone.doubleSidedGI);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(clone);
        }
    }

    [Test]
    public void All_StaticMesh_Materials_With_TwoSided_Original_Props_Have_CullOff()
    {
        L2TwoSidedMaterials.EnsureLoaded();
        string smRoot = Path.Combine(DataRoot, "StaticMeshes");
        Assert.IsTrue(Directory.Exists(smRoot), smRoot);

        var cullRe = new Regex(@"^\s*-\s*_Cull:\s*([0-9.]+)", RegexOptions.Multiline);
        var dsgiRe = new Regex(@"^\s*m_DoubleSidedGI:\s*(\d+)", RegexOptions.Multiline);
        var bad = new List<string>();
        int checkedCount = 0;

        foreach (string matPath in Directory.EnumerateFiles(smRoot, "*.mat", SearchOption.AllDirectories))
        {
            if (!string.Equals(Path.GetFileName(Path.GetDirectoryName(matPath)), "Materials", StringComparison.OrdinalIgnoreCase))
                continue;
            string name = Path.GetFileNameWithoutExtension(matPath);
            if (!L2TwoSidedMaterials.TryResolve(name, out bool twoSided) || !twoSided)
                continue;

            checkedCount++;
            string yaml = File.ReadAllText(matPath);
            Match cm = cullRe.Match(yaml);
            if (!cm.Success || !float.TryParse(cm.Groups[1].Value, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float cull) || cull > 0.5f)
            {
                bad.Add(Path.GetRelativePath(smRoot, matPath) + " (_Cull=" + (cm.Success ? cm.Groups[1].Value : "missing") + ")");
                continue;
            }
            Match dm = dsgiRe.Match(yaml);
            if (!dm.Success || dm.Groups[1].Value != "1")
            {
                bad.Add(Path.GetRelativePath(smRoot, matPath) + " (m_DoubleSidedGI=" + (dm.Success ? dm.Groups[1].Value : "missing") + ")");
            }
        }

        Assert.Greater(checkedCount, 200, "Expected to audit >200 TwoSided StaticMesh materials");
        Assert.AreEqual(0, bad.Count,
            "StaticMesh materials with TwoSided = true in Interlude props must have _Cull: 0 and m_DoubleSidedGI: 1:\n"
            + string.Join("\n", bad));
    }
}
