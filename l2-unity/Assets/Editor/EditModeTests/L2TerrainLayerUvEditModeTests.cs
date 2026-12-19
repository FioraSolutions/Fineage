#if UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Layer UV repeat / pan / rotation, checked against the shipped terrain materials.
/// Repeat UU is <c>TerrainScale * (UScale, VScale)</c> (UE2 ATerrainInfo::CalcLayerTexCoords), matching the terrain bake.
///
/// The layers come from <see cref="L2TerrainInfoParser"/>, never from a private re-parse of the dump
/// text: a local reader used to drop <c>Texture=None</c> slots and number the rest by position, which
/// is the very bug that shifted the alphamap channels. One parser, one numbering.
/// </summary>
public class L2TerrainLayerUvEditModeTests
{
    [Test]
    public void Missing_scale_names_the_layer()
    {
        var errors = new List<string>();
        Assert.IsFalse(L2TerrainLayerUv.TryRepeat(0f, 128f, 1f, 1f, 0f, 0f, "T_oren.Obase_1", errors, out _));
        Assert.AreEqual(1, errors.Count);
        StringAssert.Contains("Obase_1", errors[0]);
        StringAssert.Contains("Scale", errors[0]);
    }

    [Test]
    public void Missing_uscale_is_not_replaced_with_one()
    {
        var errors = new List<string>();
        Assert.IsFalse(L2TerrainLayerUv.TryRepeat(128f, 128f, 0f, 1f, 0f, 0f, "T_sland.SL_S3", errors, out _));
        StringAssert.Contains("UScale", errors[0]);
        StringAssert.Contains("SL_S3", errors[0]);
    }

    [Test]
    public void Repeat_is_terrain_scale_times_uscale()
    {
        var errors = new List<string>();
        Assert.IsTrue(L2TerrainLayerUv.TryRepeat(128f, 128f, 2f, 2f, -0.439f, 0.046f, "SL_WR", errors, out Vector4 repeat));
        Assert.AreEqual(0, errors.Count);
        Assert.AreEqual(256f, repeat.x, 1e-3f);
        Assert.AreEqual(256f, repeat.y, 1e-3f);
        Assert.AreEqual(-0.439f, repeat.z, 1e-4f);
        Assert.AreEqual(0.046f, repeat.w, 1e-4f);

        Vector2 uv = L2TerrainLayerUv.Sample(128f, 64f, 9f, repeat, 0f, 0);
        Assert.AreEqual(128f / 256f + repeat.z, uv.x, 1e-3f);
        Assert.AreEqual(64f / 256f + repeat.w, uv.y, 1e-3f);
    }

    [Test]
    public void Vertical_axes_use_world_height()
    {
        var repeat = new Vector4(128f, 128f, 0f, 0f);
        Vector2 xz = L2TerrainLayerUv.Sample(64f, 999f, 32f, repeat, 0f, 1);
        Assert.AreEqual(0.5f, xz.x, 1e-3f);
        Assert.AreEqual(0.25f, xz.y, 1e-3f);
        Vector2 yz = L2TerrainLayerUv.Sample(999f, 32f, 64f, repeat, 0f, 2);
        Assert.AreEqual(0.25f, yz.x, 1e-3f);
        Assert.AreEqual(0.5f, yz.y, 1e-3f);
    }

    [Test]
    public void Quarter_turn_rotates_the_repeat()
    {
        Vector2 uv = L2TerrainLayerUv.Sample(32f, 0f, 0f, new Vector4(128f, 128f, 0f, 0f), 16384f, 0);
        Assert.AreEqual(0f, uv.x, 1e-3f);
        Assert.AreEqual(0.25f, uv.y, 1e-3f);
    }

    [Test]
    public void Talking_island_mountain_overlay_repeats_every_128_uu()
    {
        TerrainDecoGapExpectations.ExpectMissingDecoMeshes("17_25");
        List<LayerRow> layers = ReadLayers("17_25");
        LayerRow rock = Find(layers, "T_sland.SL_S3");
        Assert.AreEqual(128f, rock.RepeatU, 1e-3f);
        Assert.AreEqual(128f, rock.RepeatV, 1e-3f);
        LayerRow shore = Find(layers, "T_sland.SL_WR");
        Assert.AreEqual(256f, shore.RepeatU, 1e-3f);
        LayerRow baseDirt = Find(layers, "T_texture.Texture.Base");
        Assert.AreEqual(128f, baseDirt.RepeatU, 1e-3f);
        AssertMat("17_25", layers);
    }

    [Test]
    public void Gludio_obase_repeats_every_128_uu()
    {
        TerrainDecoGapExpectations.ExpectMissingDecoMeshes("19_21");
        List<LayerRow> layers = ReadLayers("19_21");
        LayerRow rock = Find(layers, "T_oren.Obase_1");
        Assert.AreEqual(128f, rock.RepeatU, 1e-3f);
        Assert.AreEqual(128f, rock.RepeatV, 1e-3f);
        Assert.AreEqual(1, rock.Index);
        LayerRow cliff = Find(layers, "T_Gludio.GUC01");
        Assert.AreEqual(256f, cliff.RepeatU, 1e-3f);
        AssertMat("19_21", layers);
    }

    [Test]
    public void Every_shipped_terrain_mat_uses_the_official_repeat()
    {
        // One tile cannot be read from the repo, and the strict loader is right to refuse it. Assert the
        // exact failure here instead of skipping the tile or weakening the loader:
        //   19_17  names T_themepark.17_16BG, a diffuse no client .utx carries (#2057).
        // The l2_lobby layer 21 mask Lobby_terrain_t.H_M_05 is committed now (#2062), so the lobby goes
        // through the loop below like every other tile; a mask that goes missing again fails there with
        // the strict loader's message (tile, slot, ref, path). 19_17 throws on a layer before its
        // DecoLayers lines are reached, so its deco gaps (#2016) never get logged and are not expected.
        var missingDiffuse = Assert.Throws<System.InvalidOperationException>(() => ReadLayers("19_17"));
        StringAssert.Contains("T_themepark", missingDiffuse.Message);
        StringAssert.Contains("17_16BG", missingDiffuse.Message);
        StringAssert.Contains("19_17", missingDiffuse.Message);

        string maps = Path.Combine(Application.dataPath, "Resources/Data/Maps");
        int tiles = 0;
        foreach (string info in Directory.GetFiles(maps, "TerrainInfo0.txt", SearchOption.AllDirectories))
        {
            string tile = new DirectoryInfo(Path.GetDirectoryName(info)).Parent.Name;
            if (tile == "19_17")
                continue; // asserted above; not rebuildable until #2057 is fixed
            TerrainDecoGapExpectations.ExpectMissingDecoMeshes(tile);
            List<LayerRow> layers = ReadLayers(tile);
            Assert.LessOrEqual(layers.Count, L2TerrainLayerUv.ShaderLayerCap, tile);
            AssertMat(tile, layers);
            tiles++;
        }
        Assert.GreaterOrEqual(tiles, 39);
    }

    static LayerRow Find(List<LayerRow> layers, string texture)
    {
        for (int i = 0; i < layers.Count; i++)
        {
            if (layers[i].Texture == texture)
                return layers[i];
        }
        Assert.Fail("missing " + texture);
        return null;
    }

    /// <summary>
    /// The tile material must carry the official repeat/pan/rotation for every painted layer, in writer
    /// order. A mismatch means the bake wrote a different channel than the dump says.
    /// </summary>
    static void AssertMat(string tile, List<LayerRow> layers)
    {
        string matPath = Path.Combine(Application.dataPath, "Resources/Data/Maps", tile, tile + "_Mat.mat");
        Assert.IsTrue(File.Exists(matPath), matPath);
        string text = File.ReadAllText(matPath);
        for (int i = 0; i < layers.Count; i++)
        {
            LayerRow row = layers[i];
            Vector4 uv = ReadVec(text, "_Layer_" + i + "_UV");
            Assert.AreEqual(row.RepeatU, uv.x, 1e-3f, tile + " layer " + i + " " + row.Texture + " U");
            Assert.AreEqual(row.RepeatV, uv.y, 1e-3f, tile + " layer " + i + " " + row.Texture + " V");
            Assert.AreEqual(row.UPan, uv.z, 1e-3f, tile + " layer " + i + " pan U");
            Assert.AreEqual(row.VPan, uv.w, 1e-3f, tile + " layer " + i + " pan V");
            Vector4 xform = ReadVec(text, "_Layer_" + i + "_Xform");
            Assert.AreEqual(row.Rotation, xform.x, 1e-2f, tile + " layer " + i + " rotation");
            Assert.AreEqual(row.Axis, xform.y, 1e-3f, tile + " layer " + i + " axis");
        }
    }

    static Vector4 ReadVec(string text, string key)
    {
        var m = Regex.Match(text, key + @"_?: \{r: ([-0-9.]+), g: ([-0-9.]+), b: ([-0-9.]+), a: ([-0-9.]+)\}");
        Assert.IsTrue(m.Success, key);
        return new Vector4(
            float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture),
            float.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture),
            float.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture),
            float.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture));
    }

    static List<LayerRow> ReadLayers(string tile)
    {
        L2TerrainInfo info = L2TerrainInfoParser.ParseTerrainInfo0(tile);
        Assert.IsNotNull(info, tile + " TerrainInfo");
        Assert.Greater(info.terrainScale.x, 1e-4f, tile + " TerrainScale.x");
        Assert.Greater(info.terrainScale.y, 1e-4f, tile + " TerrainScale.y");

        var layers = new List<LayerRow>();
        foreach (L2TerrainLayer layer in info.uvLayers)
        {
            if (layer.texture == null)
                continue;

            string refText = layer.diffuseTextureRef;
            var match = Regex.Match(refText ?? string.Empty, @"Texture=Texture'([^']+)'");
            Assert.IsTrue(match.Success, tile + " layer " + layer.sourceIndex + " texture ref");

            var errors = new List<string>();
            Assert.IsTrue(
                L2TerrainLayerUv.TryRepeat(info.terrainScale.x, info.terrainScale.y, layer.uScale, layer.vScale,
                    layer.uPan, layer.vPan, match.Groups[1].Value, errors, out Vector4 repeat),
                string.Join("; ", errors.ToArray()));

            layers.Add(new LayerRow
            {
                Index = layer.sourceIndex,
                Texture = match.Groups[1].Value,
                RepeatU = repeat.x,
                RepeatV = repeat.y,
                UPan = repeat.z,
                VPan = repeat.w,
                Rotation = layer.textureRotation,
                Axis = layer.textureMapAxis,
            });
        }
        return layers;
    }

    sealed class LayerRow
    {
        public int Index;
        public string Texture;
        public float RepeatU;
        public float RepeatV;
        public float UPan;
        public float VPan;
        public float Rotation;
        public int Axis;
    }
}
#endif
