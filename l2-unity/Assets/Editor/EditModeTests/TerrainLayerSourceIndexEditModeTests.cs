#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Locks the layer slot from the TerrainInfo dump through the real parser, not a copy of the text
/// format. The slot is the layer identity (UE2 declares <c>Layers[32]</c>), and the writer names layer
/// assets and alphamap channels by it; a parser that renumbers by insertion order repaints the tile.
///
/// Every test that parses a real tile declares the log lines that tile legitimately produces, so a new
/// unexpected error still fails the run instead of being swallowed by a blanket filter.
/// </summary>
public class TerrainLayerSourceIndexEditModeTests
{
    /// <summary>
    /// Parsing a tile also parses its deco layers, and 34 tiles name deco static meshes that were never
    /// imported (tracked in #2016). That is a deco-asset gap, not a UV layer contract violation: declare
    /// exactly that error line so any other unexpected log still fails the test. A blanket
    /// <c>ignoreFailingMessages</c> would hide a real UV regression behind an unrelated deco message.
    /// </summary>
    static void ExpectKnownDecoMeshGaps(string tile)
    {
        string[] refs = KnownDecoMeshGaps
            .Where(r => r.StartsWith(tile + ":", System.StringComparison.Ordinal))
            .Select(r => r.Substring(tile.Length + 1))
            .ToArray();
        foreach (string reference in refs)
        {
            LogAssert.Expect(LogType.Error,
                new System.Text.RegularExpressions.Regex(
                    @"\[Interlude deco\] missing StaticMesh .*" + System.Text.RegularExpressions.Regex.Escape(reference) + ".*"));
        }
    }

    /// <summary>
    /// Tile → deco static mesh references that are not imported (#2016). Only what the tests below parse,
    /// so the list stays a statement about these tiles and nothing else.
    /// </summary>
    static readonly string[] KnownDecoMeshGaps =
    {
        "22_22:field_deco_S.dion_giran_grass.dion_grass012",
        "22_22:field_deco_S.Gludio_Grass.Gludio_General_grass004",
        "22_22:field_deco_S.dion_giran_grass.Dion_flower_001",
        "21_21:field_deco_S.dion_giran_grass.dion_grass012",
        "21_21:field_deco_S.dion_giran_grass.dion_grass009",
    };

    [Test]
    public void Parser_keeps_sparse_slots_for_giran_south()
    {
        ExpectKnownDecoMeshGaps("22_22");
        L2TerrainInfo info = L2TerrainInfoParser.ParseTerrainInfo0("22_22");
        Assert.IsNotNull(info, "22_22 TerrainInfo");

        int[] parsed = info.uvLayers.Select(l => l.sourceIndex).ToArray();
        CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 31 }, parsed,
            "22_22 layer slots as parsed");
    }

    [Test]
    public void Parser_keeps_the_layer_the_old_writer_dropped()
    {
        ExpectKnownDecoMeshGaps("21_21");
        L2TerrainInfo info = L2TerrainInfoParser.ParseTerrainInfo0("21_21");
        Assert.IsNotNull(info, "21_21 TerrainInfo");

        int[] parsed = info.uvLayers.Select(l => l.sourceIndex).ToArray();
        CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8 }, parsed, "21_21 layer slots");

        L2TerrainLayer diS2 = info.uvLayers.FirstOrDefault(
            l => l.diffuseTextureRef != null && l.diffuseTextureRef.Contains("DI_S2"));
        Assert.IsNotNull(diS2, "21_21 DI_S2 must survive the parse");
        Assert.AreEqual(1, diS2.sourceIndex, "21_21 DI_S2 slot");
    }

    [Test]
    public void Tail_slot_with_no_mask_paints_nothing_and_is_not_a_channel()
    {
        // 16_25 slot 10 is WR_02: a texture with AlphaMap=none. UE2 draws it with no weight, so it is
        // not a layer; the writer drops it and the remaining slots keep their numbers. This is the one
        // case in the world where a painted-looking slot is legitimately not painted.
        LogAssert.Expect(LogType.Warning,
            new System.Text.RegularExpressions.Regex(".*16_25.*layer slot 10.*AlphaMap.*"));

        L2TerrainInfo info = L2TerrainInfoParser.ParseTerrainInfo0("16_25");
        Assert.IsNotNull(info, "16_25 TerrainInfo");

        L2TerrainLayer tail = info.uvLayers.FirstOrDefault(l => l.sourceIndex == 10);
        Assert.IsNotNull(tail, "16_25 must still parse slot 10");
        Assert.IsNotNull(tail.texture, "16_25 slot 10 has a diffuse texture");
        Assert.IsNull(tail.alphaMap, "16_25 slot 10 has AlphaMap=none");

        int painted = info.uvLayers.Count(l => l.texture != null && l.alphaMap != null);
        Assert.AreEqual(10, painted, "16_25 paints slots 0..9 only");
    }

    [Test]
    public void Parser_slot_is_never_the_list_position_when_the_dump_skips_one()
    {
        // Every tile where the dump skips a slot must show it in sourceIndex. If the parser had gone
        // back to positional numbering, those two values would be equal and the check would pass
        // vacuously, so assert the skip exists first.
        ExpectKnownDecoMeshGaps("22_22");
        L2TerrainInfo info = L2TerrainInfoParser.ParseTerrainInfo0("22_22");
        Assert.IsNotNull(info, "22_22 TerrainInfo");

        bool sawSparse = false;
        for (int i = 0; i < info.uvLayers.Count; i++)
        {
            if (info.uvLayers[i].sourceIndex != i)
                sawSparse = true;
            else if (sawSparse)
                Assert.Fail("22_22 layer " + i + " collapsed back to its list position");
        }
        Assert.IsTrue(sawSparse, "22_22 must parse at least one sparse slot");
    }
}
#endif
