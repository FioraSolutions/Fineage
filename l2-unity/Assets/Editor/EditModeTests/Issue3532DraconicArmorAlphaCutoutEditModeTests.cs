using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>#3532 — Draconic Leather (t89) and other paperdoll armor stems need UE2 AlphaTest on ActorModulate2X.</summary>
public sealed class Issue3532DraconicArmorAlphaCutoutEditModeTests
{
    const string MatFolder = "Assets/Resources/Data/SysTextures/MMagic/Materials";

    static readonly string[] DraconicT89Stems =
    {
        "MMagic_m011_t89_l",
        "MMagic_m011_t89_u",
    };

    [Test]
    public void Armor_body_name_regex_matches_draconic_leather_stems()
    {
        for (int i = 0; i < DraconicT89Stems.Length; i++)
        {
            Assert.IsTrue(
                L2ActorArmorMaterial.IsArmorBodyMaterialName(DraconicT89Stems[i]),
                DraconicT89Stems[i]);
        }

        Assert.IsFalse(L2ActorArmorMaterial.IsArmorBodyMaterialName("MMagic_m00_ah"));
    }

    [Test]
    public void Cutout_table_lists_draconic_leather_with_retail_alpha_ref()
    {
        for (int i = 0; i < DraconicT89Stems.Length; i++)
        {
            string stem = DraconicT89Stems[i];
            Assert.IsTrue(
                L2ActorArmorMaterial.TryGetCutoutAlphaRef(stem, out int alphaRef),
                stem + " missing from " + L2ActorArmorMaterial.CutoutTableRelative);
            Assert.Greater(alphaRef, 0, stem);
            Assert.AreEqual(128, alphaRef, stem);
        }
    }

    [Test]
    public void Resolve_expects_alpha_cutout_for_draconic_leather_without_props()
    {
        var empty = new Dictionary<string, string>();
        for (int i = 0; i < DraconicT89Stems.Length; i++)
        {
            string stem = DraconicT89Stems[i];
            var r = L2ActorMaterialSetup.Resolve(stem, empty);
            Assert.AreEqual(L2ActorMaterialSetup.SurfaceMode.AlphaCutout, r.mode, stem + " " + r.detail);
        }
    }

    [Test]
    public void Committed_draconic_leather_materials_ship_alpha_clip_and_cutout_queue()
    {
        for (int i = 0; i < DraconicT89Stems.Length; i++)
        {
            string stem = DraconicT89Stems[i];
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "/" + stem + ".mat");
            Assert.IsNotNull(mat, stem);
            Assert.AreEqual(L2ActorMaterialSetup.ActorShaderName, mat.shader.name, stem);
            Assert.IsTrue(mat.IsKeywordEnabled("_ALPHATEST_ON"), stem);
            Assert.GreaterOrEqual(mat.GetFloat("_AlphaClip"), 1f, stem);
            Assert.AreEqual(2450, mat.renderQueue, stem);
            Assert.IsFalse(L2ActorMaterialSetup.MaterialLooksLikeActorOpaqueMismatch(mat), stem);
        }
    }
}