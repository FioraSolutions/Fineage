#if UNITY_EDITOR
using System;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using System.Text.RegularExpressions;

/// <summary>
/// The four rows of the empty-slot table for the terrain material writer. Emptiness is decided by the
/// source TerrainInfo reference (Texture=None / absent), never by a null Unity texture.
/// </summary>
public class L2TerrainSourceSlotRuleEditModeTests
{
    static Texture2D Tex() => new Texture2D(4, 4);

    static L2TerrainLayer Layer(int slot, string reference, Texture2D texture, Texture2D alpha, float u = 1f, float v = 1f)
    {
        return new L2TerrainLayer
        {
            sourceIndex = slot,
            diffuseTextureRef = reference,
            texture = texture,
            alphaMap = alpha,
            uScale = u,
            vScale = v,
        };
    }

    [Test]
    public void TextureNone_or_absent_is_an_empty_slot_even_when_scales_are_zero()
    {
        var none = Layer(3, "Texture=None", null, null, 0f, 0f);
        var absent = Layer(4, null, null, null, 0f, 0f);
        Assert.AreEqual(L2TerrainSourceSlotRule.SlotKind.Empty, L2TerrainSourceSlotRule.Classify("t", none));
        Assert.AreEqual(L2TerrainSourceSlotRule.SlotKind.Empty, L2TerrainSourceSlotRule.Classify("t", absent));
        Assert.AreEqual(L2TerrainSourceSlotRule.SlotKind.Empty, L2TerrainSourceSlotRule.Classify("t", null));
    }

    [Test]
    public void Empty_slots_keep_later_source_slot_numbers()
    {
        Texture2D tex = Tex();
        var layers = new System.Collections.Generic.List<L2TerrainLayer>
        {
            Layer(0, "Texture'T_texture.Texture.Base'", tex, null),
            Layer(1, "Texture=None", null, null, 0f, 0f),
            Layer(3, "Texture'T_x.Later'", tex, tex),
            Layer(31, "Texture=None", null, null, 0f, 0f),
        };
        L2TerrainLayer[] slots = L2TerrainSourceSlotRule.PlaceBySourceSlot("t", layers);
        Assert.AreEqual(32, slots.Length);
        Assert.AreSame(layers[1], slots[1]);
        Assert.AreEqual(L2TerrainSourceSlotRule.SlotKind.Empty, L2TerrainSourceSlotRule.Classify("t", slots[1]));
        Assert.IsNull(slots[2], "slot absent from the dump stays reserved");
        Assert.AreSame(layers[2], slots[3], "later layer keeps its source slot 3");
        Assert.AreEqual(L2TerrainSourceSlotRule.SlotKind.Empty, L2TerrainSourceSlotRule.Classify("t", slots[2]));
    }

    [Test]
    public void Texture_set_but_Unity_texture_missing_is_an_error()
    {
        var layer = Layer(2, "Texture'T_x.Missing'", null, Tex());
        LogAssert.Expect(LogType.Error, new Regex(".*layer slot 2.*did not load.*"));
        var ex = Assert.Throws<InvalidOperationException>(() => L2TerrainSourceSlotRule.Classify("22_22", layer));
        StringAssert.Contains("22_22", ex.Message);
        StringAssert.Contains("Texture'T_x.Missing'", ex.Message);
    }

    [Test]
    public void Overlay_with_texture_but_no_AlphaMap_is_an_error()
    {
        var layer = Layer(5, "Texture'T_x.Overlay'", Tex(), null);
        LogAssert.Expect(LogType.Error, new Regex(".*layer slot 5.*no AlphaMap.*"));
        Assert.Throws<InvalidOperationException>(() => L2TerrainSourceSlotRule.Classify("t", layer));
    }

    [Test]
    public void Base_layer_without_AlphaMap_is_painted()
    {
        var layer = Layer(0, "Texture'T_texture.Texture.Base'", Tex(), null);
        Assert.AreEqual(L2TerrainSourceSlotRule.SlotKind.Painted, L2TerrainSourceSlotRule.Classify("t", layer));
    }

    [TestCase(0f, 1f)]
    [TestCase(1f, 0f)]
    public void Texture_set_with_zero_scale_is_an_error(float u, float v)
    {
        var layer = Layer(6, "Texture'T_x.Zero'", Tex(), Tex(), u, v);
        LogAssert.Expect(LogType.Error, new Regex(".*layer slot 6.*zero scale.*"));
        Assert.Throws<InvalidOperationException>(() => L2TerrainSourceSlotRule.Classify("t", layer));
    }

    [Test]
    public void Painted_overlay_with_texture_mask_and_scales_is_painted()
    {
        var layer = Layer(1, "Texture'T_x.Ok'", Tex(), Tex());
        Assert.AreEqual(L2TerrainSourceSlotRule.SlotKind.Painted, L2TerrainSourceSlotRule.Classify("t", layer));
    }

    [Test]
    public void Real_tiles_classify_without_error_except_known_16_25_tail()
    {
        // Documents the source data: no tile has a gap followed by a real layer or a zero scale.
        // 16_25 slot 10 (WR_02) names a Texture with AlphaMap=None: isolated 2-arg Classify refuses it, while full-stack 3-arg Classify skips it with a warning as a trailing slot.
        foreach (string tile in new[] { "22_22", "l2_lobby", "16_26" })
        {
            TerrainDecoGapExpectations.ExpectMissingDecoMeshes(tile);
            L2TerrainInfo info = L2T3DInfoParser.LoadMetadata(tile);
            L2TerrainLayer[] slots = L2TerrainSourceSlotRule.PlaceBySourceSlot(tile, info.uvLayers);
            int painted = 0;
            for (int i = 0; i < slots.Length; i++)
                if (L2TerrainSourceSlotRule.Classify(tile, slots[i]) == L2TerrainSourceSlotRule.SlotKind.Painted)
                    painted++;
            Assert.Greater(painted, 0, tile);
        }
    }
}
#endif
