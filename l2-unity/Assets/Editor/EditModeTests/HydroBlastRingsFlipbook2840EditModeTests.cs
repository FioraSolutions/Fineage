using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2840: Hydro Blast target Rings (el_hydro_blast_ta / SpriteEmitter1 / fx_m_t0061) must sample
/// the lower ring atlas cell only, not bleed the striped upper half of the 1×2 sheet.
/// </summary>
public sealed class HydroBlastRingsFlipbook2840EditModeTests
{
    const string TaUcPath = "Assets/Resources/Data/Effects/el_hydro_blast_v1235/el_hydro_blast_ta.uc";
    const string RingsMatPath =
        "Assets/Resources/Data/Effects/el_hydro_blast_v1235/el_hydro_blast_ta/SpriteEmitter1.mat";
    const string TexturePath =
        "Assets/Resources/Data/Textures/LineageEffectsTextures/fx_m_t0061.png";

    [Test]
    public void Hydro_blast_ta_Rings_uc_and_material_flipbook_match_generator()
    {
        Assert.IsTrue(
            L2EffectUcEmitterParser.TryParseFileInfo(TaUcPath, out UcFileInfo info, out string err),
            err);
        UcEmitterDefinition rings = info.Emitters.Find(e => e.EmitterName == "SpriteEmitter1");
        Assert.IsNotNull(rings, "SpriteEmitter1 Rings emitter missing from el_hydro_blast_ta.uc");
        Assert.AreEqual("Rings", rings.ParticleSlotName);
        Assert.IsTrue(rings.UseRandomSubdivision);
        Assert.AreEqual(1, rings.TextureUSubdivisions);
        Assert.AreEqual(2, rings.TextureVSubdivisions);
        Assert.AreEqual(1, rings.SubdivisionStart);
        Assert.AreEqual(2, rings.SubdivisionEnd);

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(RingsMatPath);
        Assert.IsNotNull(mat);
        Assert.AreEqual(2f, mat.GetFloat("_FlipbookMode"), "UseRandomSubdivision -> flipbook mode Random");
        Assert.AreEqual(1f, mat.GetFloat("_TextureUSubdivisions"));
        Assert.AreEqual(2f, mat.GetFloat("_TextureVSubdivisions"));
        Assert.AreEqual(2f, mat.GetFloat("_SubdivisionStart"), "adjacent pair 1..2 collapses to End=2 for random");
        Assert.AreEqual(2f, mat.GetFloat("_SubdivisionEnd"));
        Assert.AreEqual(2f, mat.GetFloat("_StaticSubdivision"));
        Assert.AreEqual(2f, mat.GetFloat("_OrientationMode"), "UseDirectionAs PTDU_Normal");
    }

    [Test]
    public void Fx_m_t0061_one_by_two_random_subdivision_resolves_to_ring_cell_not_striped_cell()
    {
        int uSub = 1;
        int vSub = 2;
        // UC SubdivisionStart=1 SubdivisionEnd=2 (adjacent single-cell encoding).
        int cell = L2FxFlipbookCpuReference.RandomSubdivisionFrameExclusive(1, 2, uSub, vSub);
        Assert.AreEqual(1, cell, "1×2 sheet: cell 1 is the lower ring; cell 0 is the striped upper half");

        int timed = L2FxFlipbookCpuReference.FrameIndexTimedAdjacent(1, 2);
        Assert.AreEqual(2, timed, "timed adjacent pair uses End index");
        Assert.AreEqual(cell, Mathf.Clamp(timed, 0, uSub * vSub - 1));
    }

    [Test]
    public void Ring_cell_atlas_uv_stays_in_lower_half_with_half_texel_inset()
    {
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
        Assert.IsNotNull(tex);
        Assert.AreEqual(128, tex.width);
        Assert.AreEqual(256, tex.height);

        Vector2 inv = new Vector2(1f / tex.width, 1f / tex.height);
        int ringCell = L2FxFlipbookCpuReference.RandomSubdivisionFrameExclusive(1, 2, 1, 2);

        Vector2 corner00 = L2FxFlipbookCpuReference.FlipbookAtlasUv(Vector2.zero, ringCell, 1, 2, inv);
        Vector2 corner11 = L2FxFlipbookCpuReference.FlipbookAtlasUv(Vector2.one, ringCell, 1, 2, inv);

        Assert.Less(corner00.y, 0.5f, "ring cell min V must stay below mid-line (no upper-half stripes)");
        Assert.Less(corner11.y, 0.5f, "ring cell max V must stay below mid-line with half-texel inset");
        Assert.Greater(corner11.y, corner00.y);

        Vector2 withoutInset = L2FxFlipbookCpuReference.FlipbookAtlasUv(
            Vector2.one, ringCell, 1, 2, Vector2.zero);
        Assert.AreEqual(0.5f, withoutInset.y, 1e-5f, "without inset the quad corner hits the cell seam at 0.5");
        Assert.Less(corner11.y, withoutInset.y, "inset pulls the corner away from the neighboring cell");
    }

    [Test]
    public void Unified_sprite_pass_enables_flipbook_texel_inset()
    {
        string pass = System.IO.File.ReadAllText(System.IO.Path.Combine(
            Application.dataPath,
            "Resources/Data/Shaders/Skills/Common/SpriteEmitter/L2FxUnifiedSpriteEmitter.Pass.hlsl"));
        StringAssert.Contains("L2FX_FLIPBOOK_TEXEL_SIZE", pass);
        StringAssert.Contains("_MainTex_TexelSize", pass);
        StringAssert.Contains("L2Fx_FlipbookAtlasUV", pass);
    }
}