using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #3538 Elven Village arch decals: retail <c>Oren_HEV_S.usx</c> binds <c>Shader</c> rows
/// (<c>elf_vi_0002</c>, …) with OB_Normal Opacity blend on entrance meshes (e.g.
/// <c>O_E_GDS_Ent</c>, gates); <c>O_E_GDS_Main</c> hull slot 16 uses plain
/// <c>Texture'oren_hev_t.elf_vi_002'</c> (opaque).
/// </summary>
public sealed class Issue3538ElvenVillageArchAlphaEditModeTests
{
    const string OrenPkg = "oren_hev_t";
    const string GodadPkg = "godad_catacomb_t";
    const float Cutoff127 = 0.49803922f;
    const string GdsEntProps =
        "Assets/Resources/Data/StaticMeshes/Oren_HEV_S/StaticMesh/O_E_GDS_Ent.props.txt";
    const string ElfVi0002Props =
        "Assets/Resources/Data/Textures/oren_hev_t/Shader/elf_vi_0002.props.txt";

    static readonly string[] OrenArchOpacityShaders =
    {
        "elf_vi_0002", "elf_vi_0006", "efl_vi_022_shader", "elf_vi_025_shader", "elf_vi_026_shader",
        "elf_vi_034_shader",
    };

    [Test]
    public void Godad_cataking_light001_bMasked_is_cutout_not_alpha_blend()
    {
        const string tex = "cataking_light001";
        Assert.IsTrue(L2Ue2PlainTextureFlags.TryHasTableRow(GodadPkg, tex));
        Assert.IsTrue(L2Ue2PlainTextureFlags.TryGetMaskedCutout(GodadPkg, tex, out bool cutout) && cutout);
        Assert.IsFalse(L2Ue2PlainTextureFlags.TryGetBareAlphaBlend(GodadPkg, tex, out bool blend) && blend);

        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.BareCommittedWorldTexture(GodadPkg, tex);
        Assert.IsTrue(eval.AlphaTest);
        Assert.AreEqual(127, eval.AlphaRef);
        Assert.IsFalse(L2Ue2MaterialApply.IsBlended(eval));
    }

    [Test]
    public void Godad_cata_room_deco_f01_bAlphaTexture_is_blend_not_cutout()
    {
        const string tex = "godad_cata_room_deco_f01";
        Assert.IsTrue(L2Ue2PlainTextureFlags.TryHasTableRow(GodadPkg, tex));
        Assert.IsFalse(L2Ue2PlainTextureFlags.TryGetMaskedCutout(GodadPkg, tex, out bool cutout) && cutout);
        Assert.IsTrue(L2Ue2PlainTextureFlags.TryGetBareAlphaBlend(GodadPkg, tex, out bool blend) && blend);

        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.BareCommittedWorldTexture(GodadPkg, tex);
        Assert.IsFalse(eval.AlphaTest);
        Assert.IsTrue(L2Ue2MaterialApply.IsBlended(eval));
    }

    [TestCase("Assets/Resources/Data/Textures/godad_catacomb_t/Materials/cataking_light001.mat")]
    public void Committed_bMasked_bare_material_is_alpha_cutout(string assetPath)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        Assert.IsNotNull(mat, assetPath);
        Assert.IsTrue(L2Ue2MaterialApply.MaterialHasCommittedAlphaTest(mat), assetPath);
        Assert.IsTrue(
            L2Ue2MaterialApply.TryGetAlphaClipThreshold(mat, out float threshold)
                && threshold >= Cutoff127 - 0.02f,
            assetPath + " cutoff");
    }

    [Test]
    public void O_E_GDS_Main_slot_elf_vi_002_is_bare_texture_role_not_shader()
    {
        const string mainProps =
            "Assets/Resources/Data/StaticMeshes/Oren_HEV_S/StaticMesh/O_E_GDS_Main.props.txt";
        var refs = L2StaticMeshActorMaterialSlots.ParseMaterialRefs(File.ReadAllText(mainProps));
        Assert.Greater(refs.Count, 16);
        StringAssert.Contains("elf_vi_002", refs[16]);
        Assert.IsTrue(
            L2StaticMeshCommittedMatBinding.IsBareCommittedWorldTextureSlot("elf_vi_002"),
            "retail hull binds Texture, not Shader object name");
        Assert.IsFalse(
            L2TwoSidedMaterials.TryGetPackageProps(OrenPkg, "elf_vi_002", out _),
            "bare slot must not have Shader props row");
    }

    [Test]
    public void O_E_GDS_Ent_slot_16_binds_retail_opacity_shader_elf_vi_0002()
    {
        Assert.IsTrue(File.Exists(GdsEntProps), GdsEntProps);
        var refs = L2StaticMeshActorMaterialSlots.ParseMaterialRefs(File.ReadAllText(GdsEntProps));
        Assert.Greater(refs.Count, 16);
        Assert.That(refs[16], Does.EndWith("elf_vi_0002").IgnoreCase);
        Assert.IsTrue(L2TwoSidedMaterials.TryGetPackageProps(OrenPkg, "elf_vi_0002", out _));
        Assert.IsFalse(L2StaticMeshCommittedMatBinding.IsBareCommittedWorldTextureSlot("elf_vi_0002"));
    }

    [Test]
    public void Oren_elf_vi_002_texture_has_plain_utx_flags_not_masked()
    {
        Assert.IsTrue(L2Ue2PlainTextureFlags.TryHasTableRow(OrenPkg, "elf_vi_002"));
        Assert.IsFalse(L2Ue2PlainTextureFlags.TryGetMaskedCutout(OrenPkg, "elf_vi_002", out bool cutout) && cutout);
        Assert.IsFalse(L2Ue2PlainTextureFlags.TryGetBareAlphaBlend(OrenPkg, "elf_vi_002", out bool blend) && blend);
    }

    [TestCase("Assets/Resources/Data/Textures/oren_hev_t/Materials/elf_vi_002.mat")]
    public void Oren_elf_vi_002_committed_mat_is_not_alpha_cutout(string assetPath)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        Assert.IsNotNull(mat, assetPath);
        Assert.IsFalse(L2Ue2MaterialApply.MaterialHasCommittedAlphaTest(mat), assetPath);
    }

    [Test]
    public void Oren_elf_vi_0002_shader_chain_is_opacity_blend_not_cutout()
    {
        Assert.IsTrue(File.Exists(ElfVi0002Props), ElfVi0002Props);
        L2TwoSidedMaterials.EnsureLoaded();
        Assert.IsTrue(
            L2TwoSidedMaterials.TryGetPackageChainProps(OrenPkg, "elf_vi_0002", out IReadOnlyDictionary<string, string> chain));
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(OrenPkg, "elf_vi_0002", chain);
        Assert.AreEqual(0, eval.Errors.Count, string.Join("; ", eval.Errors));
        Assert.IsFalse(eval.AlphaTest);
        Assert.IsTrue(L2Ue2MaterialApply.IsBlended(eval));
        Assert.AreEqual(5, eval.SrcBlend);
        Assert.AreEqual(10, eval.DstBlend);
        Assert.IsTrue(eval.TwoSided);
    }

    static IEnumerable OrenCommittedOpacityShaderMatPaths()
    {
        L2StaticMeshMaterialRole.ReloadForEditor();
        for (int i = 0; i < OrenArchOpacityShaders.Length; i++)
        {
            string shader = OrenArchOpacityShaders[i];
            if (!L2StaticMeshMaterialRole.TryGetCommittedMatAssetPath(OrenPkg, shader, out string matPath))
                throw new InvalidDataException(
                    "[#3538] missing committed mat index for " + OrenPkg + "." + shader);
            yield return matPath;
        }
    }

    [TestCaseSource(nameof(OrenCommittedOpacityShaderMatPaths))]
    public void Oren_opacity_shader_committed_mat_serializes_blend(string assetPath)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        Assert.IsNotNull(mat, assetPath);
        Assert.IsFalse(L2Ue2MaterialApply.MaterialHasCommittedAlphaTest(mat), assetPath);
        Assert.IsTrue(mat.HasProperty("_SrcBlend"), assetPath);
        Assert.AreEqual(5f, mat.GetFloat("_SrcBlend"), 1e-5f, assetPath + " _SrcBlend");
        Assert.AreEqual(10f, mat.GetFloat("_DstBlend"), 1e-5f, assetPath + " _DstBlend");
        Assert.AreEqual(
            (int)UnityEngine.Rendering.RenderQueue.Transparent,
            mat.renderQueue,
            assetPath + " queue");
    }

    [TestCaseSource(nameof(OrenArchOpacityShaders))]
    public void Oren_arch_opacity_shader_props_exist_per_usx_imports(string shaderName)
    {
        string propsPath = $"Assets/Resources/Data/Textures/oren_hev_t/Shader/{shaderName}.props.txt";
        Assert.IsTrue(File.Exists(propsPath), propsPath);
        L2TwoSidedMaterials.EnsureLoaded();
        Assert.IsTrue(L2TwoSidedMaterials.TryGetPackageChainProps(OrenPkg, shaderName, out var chain));
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(OrenPkg, shaderName, chain);
        Assert.AreEqual(0, eval.Errors.Count, shaderName + ": " + string.Join("; ", eval.Errors));
        Assert.IsFalse(eval.AlphaTest, shaderName);
        Assert.IsTrue(L2Ue2MaterialApply.IsBlended(eval), shaderName + " OB_Normal Opacity");
    }
}