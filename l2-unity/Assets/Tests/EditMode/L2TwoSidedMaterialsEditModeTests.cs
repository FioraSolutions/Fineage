using System.Collections.Generic;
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
        Object.DestroyImmediate(mat);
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

        Object.DestroyImmediate(fromB);
        Object.DestroyImmediate(fromAa);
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

        Object.DestroyImmediate(fromB);
        Object.DestroyImmediate(fromAa);
        Object.DestroyImmediate(texB);
        Object.DestroyImmediate(texAa);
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
        Object.DestroyImmediate(mat);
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
            Assert.GreaterOrEqual(cells.Length, 5, "unparseable index line " + (i + 1));
            inIndex.Add(cells[4] + ".txt");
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
}
