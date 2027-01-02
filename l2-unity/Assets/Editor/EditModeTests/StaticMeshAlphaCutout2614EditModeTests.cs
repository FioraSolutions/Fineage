using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2614 &amp; #2605: UE2 OB_Masked shaders and bMasked/bAlphaTexture bare UTexture world materials
/// must use alpha cutout (_AlphaClip = 1, _Cutoff = 127/255, TransparentCutout, queue 2450) in both
/// StaticMeshes/*/Materials and Textures/*/Materials, and the UE2 material pipeline must evaluate
/// OB_Masked with D3D9 AlphaRef = 127 (0x7F) instead of opaque or _Cutoff = 0.
/// </summary>
public sealed class StaticMeshAlphaCutout2614EditModeTests
{
    const string UrpLitGuid = "933532a4fcc9baf4fa0491de14d08ed7";
    const string StaticMeshMod2xGuid = "6461d5134e88a394a853599c274eba57";
    static readonly Regex ShaderGuidRe = new Regex(@"m_Shader:\s*\{fileID:\s*\d+,\s*guid:\s*([0-9a-f]{32})", RegexOptions.Compiled);
    static readonly Regex AlphaClipRe = new Regex(@"^\s*-\s*_AlphaClip:\s*([0-9.eE+-]+)", RegexOptions.Multiline | RegexOptions.Compiled);
    static readonly Regex CutoffRe = new Regex(@"^\s*-\s*_Cutoff:\s*([0-9.eE+-]+)", RegexOptions.Multiline | RegexOptions.Compiled);
    static readonly Regex RenderQueueRe = new Regex(@"^\s*m_CustomRenderQueue:\s*(-?\d+)", RegexOptions.Multiline | RegexOptions.Compiled);

    [Test]
    public void Ue2MaterialChain_OB_Masked_sets_AlphaTest_and_D3D9_AlphaRef_127()
    {
        string tmp = Path.Combine(Path.GetTempPath(), "fineage-2614-obmasked-chain-" + Guid.NewGuid().ToString("N") + ".props.txt");
        try
        {
            File.WriteAllText(tmp,
                "Diffuse = Texture'gl_v_t.Gl_C_fence'\n" +
                "OutputBlending = OB_Masked (1)\n" +
                "TwoSided = true\n" +
                "ZWrite = false\n" +
                "AlphaTest = false\n" +
                "AlphaRef = 0\n");
            var props = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Gl_C_fence_m"] = tmp,
            };
            L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("Gl_C_fence_m", props);
            Assert.IsTrue(eval.AlphaTest, "OB_Masked must enable AlphaTest");
            Assert.IsTrue(eval.HasAlphaRef, "OB_Masked must set HasAlphaRef");
            Assert.AreEqual(127, eval.AlphaRef, "UE2 D3D9 OB_Masked AlphaRef is 0x7F (127), not 0");
            Assert.IsTrue(eval.TwoSided, "TwoSided must be preserved");
        }
        finally
        {
            if (File.Exists(tmp))
                File.Delete(tmp);
        }
    }

    [Test]
    public void Ue2ShaderProps_Analyze_classifies_OB_Masked_as_MaskedCutout()
    {
        string tmp = Path.Combine(Path.GetTempPath(), "fineage-2614-obmasked-props-" + Guid.NewGuid().ToString("N") + ".props.txt");
        try
        {
            File.WriteAllText(tmp,
                "Diffuse = Texture'V_Obj_T.Light_A.StLight06'\n" +
                "OutputBlending = OB_Masked (1)\n" +
                "TwoSided = true\n" +
                "ZWrite = false\n" +
                "AlphaTest = false\n" +
                "AlphaRef = 0\n");
            var props = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["StLight06_2sm"] = tmp,
            };
            L2Ue2ShaderProps.PropsInfo info = L2Ue2ShaderProps.Analyze("StLight06_2sm", props);
            Assert.AreEqual(L2Ue2ShaderProps.RenderMode.MaskedCutout, info.mode, "OB_Masked must resolve to MaskedCutout");
            Assert.IsTrue(info.alphaTest, "OB_Masked must set alphaTest=true");
            Assert.AreEqual(127, info.alphaRef, "OB_Masked with AlphaRef=0 must default to D3D9 0x7F (127)");
            Assert.IsTrue(info.twoSided, "TwoSided must be preserved");
        }
        finally
        {
            if (File.Exists(tmp))
                File.Delete(tmp);
        }
    }

    [TestCase("Resources/Data/StaticMeshes/interior_A_s/Materials/z_A_furniture03.mat")]
    [TestCase("Resources/Data/StaticMeshes/interior_A_s/Materials/interior_A_carpet13-z.mat")]
    [TestCase("Resources/Data/StaticMeshes/interior_B_elf_s/Materials/interior_B_elf_deco_01-1_a.mat")]
    [TestCase("Resources/Data/StaticMeshes/interior_B_elf_s/Materials/interior_B_elf_deco_02.mat")]
    [TestCase("Resources/Data/StaticMeshes/interior_B_elf_s/Materials/interior_B_elf_deco_02-01-1_a.mat")]
    [TestCase("Resources/Data/StaticMeshes/interior_B_elf_s/Materials/interior_B_elf_deco_12.mat")]
    [TestCase("Resources/Data/Textures/interior_B_t/Materials/interior_B_fsign03.mat")]
    [TestCase("Resources/Data/StaticMeshes/V_Obj_S/Materials/StLight06_2sm.mat")]
    [TestCase("Resources/Data/StaticMeshes/interior_B_delf_s/Materials/interior_B_delf_doordeco-1.mat")]
    [TestCase("Resources/Data/StaticMeshes/interior_B_delf_s/Materials/interior_B_delf_bookshelf_text-1.mat")]
    [TestCase("Resources/Data/StaticMeshes/GL_V_S/Materials/Gl_C_fence_m.mat")]
    [TestCase("Resources/Data/StaticMeshes/GL_V_S/Materials/Gl_C_deco02_m.mat")]
    [TestCase("Resources/Data/StaticMeshes/Field_Deco_Artifact_S/Materials/GL_windmil_05_mask.mat")]
    [TestCase("Resources/Data/Textures/Field_Deco_Artifact_t/Materials/GL_windmil_05_mask.mat")]
    public void Reported_issue_2614_and_2605_materials_are_alpha_cutout(string relPath)
    {
        string full = Path.Combine(Application.dataPath, relPath);
        Assert.IsTrue(File.Exists(full), "Missing material: " + relPath);
        string text = File.ReadAllText(full);
        AssertCutoutContract(relPath, text);
    }

    [Test]
    public void All_OB_Masked_world_materials_have_alpha_cutout_and_nonzero_cutoff()
    {
        string texturesRoot = Path.Combine(Application.dataPath, "Resources/Data/Textures");
        string staticMeshesRoot = Path.Combine(Application.dataPath, "Resources/Data/StaticMeshes");

        var obMaskedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var obMaskedByPkg = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string propFile in Directory.GetFiles(texturesRoot, "*.props.txt", SearchOption.AllDirectories))
        {
            string body = File.ReadAllText(propFile);
            if (!body.Contains("OutputBlending = OB_Masked"))
                continue;
            string stem = Path.GetFileName(propFile);
            stem = stem.Substring(0, stem.Length - ".props.txt".Length);
            obMaskedNames.Add(stem);
            string rel = propFile.Substring(texturesRoot.Length + 1).Replace('\\', '/');
            int slash = rel.IndexOf('/');
            if (slash > 0)
                obMaskedByPkg.Add(rel.Substring(0, slash) + "|" + stem);
        }

        Assert.Greater(obMaskedNames.Count, 100, "Expected OB_Masked props in Resources/Data/Textures");

        var failures = new List<string>();
        int checkedCount = 0;

        foreach (string matFile in Directory.GetFiles(staticMeshesRoot, "*.mat", SearchOption.AllDirectories))
        {
            string stem = Path.GetFileNameWithoutExtension(matFile);
            if (!obMaskedNames.Contains(stem))
                continue;
            string text = File.ReadAllText(matFile);
            Match sm = ShaderGuidRe.Match(text);
            if (!sm.Success)
                continue;
            string sh = sm.Groups[1].Value;
            if (sh != UrpLitGuid && sh != StaticMeshMod2xGuid)
                continue;
            checkedCount++;
            string err = CheckCutoutContract(matFile, text);
            if (err != null)
                failures.Add(err);
        }

        foreach (string matFile in Directory.GetFiles(texturesRoot, "*.mat", SearchOption.AllDirectories))
        {
            string rel = matFile.Substring(texturesRoot.Length + 1).Replace('\\', '/');
            int slash = rel.IndexOf('/');
            if (slash <= 0)
                continue;
            string pkg = rel.Substring(0, slash);
            string stem = Path.GetFileNameWithoutExtension(matFile);
            if (!obMaskedByPkg.Contains(pkg + "|" + stem))
                continue;
            string text = File.ReadAllText(matFile);
            Match sm = ShaderGuidRe.Match(text);
            if (!sm.Success)
                continue;
            string sh = sm.Groups[1].Value;
            if (sh != UrpLitGuid && sh != StaticMeshMod2xGuid)
                continue;
            checkedCount++;
            string err = CheckCutoutContract(matFile, text);
            if (err != null)
                failures.Add(err);
        }

        Assert.Greater(checkedCount, 500, "Expected >500 OB_Masked world materials checked");
        Assert.IsEmpty(failures, "OB_Masked materials missing alpha cutout / cutoff:\n" + string.Join("\n", failures.GetRange(0, Math.Min(25, failures.Count))));
    }

    static void AssertCutoutContract(string label, string text)
    {
        string err = CheckCutoutContract(label, text);
        Assert.IsNull(err, err);
    }

    [Test]
    public void Interior_B_elf_deco_masked_static_mesh_materials_have_alpha_cutout()
    {
        string meshRoot = Path.Combine(Application.dataPath, "Resources/Data/StaticMeshes/interior_B_elf_s/Materials");
        if (!Directory.Exists(meshRoot))
        {
            Assert.Fail("Missing static mesh materials folder: " + meshRoot);
            return;
        }

        var failures = new List<string>();
        foreach (string matFile in Directory.GetFiles(meshRoot, "interior_B_elf_deco*.mat"))
        {
            string stem = Path.GetFileNameWithoutExtension(matFile);
            if (!IsMaskedElfDecoMaterial(stem))
                continue;
            string text = File.ReadAllText(matFile);
            string err = CheckCutoutContract(stem, text);
            if (err != null)
                failures.Add(err);
        }

        Assert.IsEmpty(
            failures,
            "interior_B_elf_deco masked materials must use alpha cutout:\n"
                + string.Join("\n", failures.GetRange(0, Math.Min(30, failures.Count))));
    }

    static bool IsMaskedElfDecoMaterial(string materialName)
    {
        if (string.IsNullOrEmpty(materialName)
            || !materialName.StartsWith("interior_B_elf_deco", StringComparison.OrdinalIgnoreCase))
            return false;
        if (L2ActorMaterialSetup.IsOriginalMaskedTexture(materialName))
            return true;
        string propsRoot = Path.Combine(Application.dataPath, "Resources/Data/Textures");
        foreach (string propFile in Directory.GetFiles(propsRoot, materialName + ".props.txt", SearchOption.AllDirectories))
        {
            if (propFile.IndexOf("/Shader/", StringComparison.Ordinal) < 0)
                continue;
            string body = File.ReadAllText(propFile);
            if (body.Contains("OutputBlending = OB_Masked"))
                return true;
        }
        return false;
    }

    static string CheckCutoutContract(string label, string text)
    {
        Match sm = ShaderGuidRe.Match(text);
        if (!sm.Success)
            return label + ": missing shader guid";
        string sh = sm.Groups[1].Value;

        Match cm = AlphaClipRe.Match(text);
        if (!cm.Success || !float.TryParse(cm.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float clip) || clip < 0.5f)
            return label + ": _AlphaClip must be 1";

        Match km = CutoffRe.Match(text);
        if (!km.Success || !float.TryParse(km.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float cutoff) || cutoff < 0.4f)
            return label + ": _Cutoff must be >= 0.4 (127/255 = 0.49803922), got " + (km.Success ? km.Groups[1].Value : "missing");

        Match qm = RenderQueueRe.Match(text);
        if (!qm.Success || qm.Groups[1].Value != "2450")
            return label + ": m_CustomRenderQueue must be 2450";

        if (!text.Contains("RenderType: TransparentCutout"))
            return label + ": RenderType must be TransparentCutout";

        if (sh == UrpLitGuid && !text.Contains("- _ALPHATEST_ON"))
            return label + ": URP Lit cutout material must enable _ALPHATEST_ON";

        return null;
    }
}
