using System;
using System.Collections.Generic;
using System.IO;

/// <summary>
/// Single bake path for <c>XX_YY_Deco.bytes</c>: <c>TerrainInfo0.txt</c> + grayscale PNG masks via <see cref="L2DecoMapReader"/>.
/// Used by the dotnet CLI and mirrored validation from the Unity menu wrapper.
/// </summary>
public static class L2DecoArchiveBakeCore
{
    public const string FileSuffix = "_Deco.bytes";

    public sealed class BakeOutcome
    {
        public bool Ok;
        public byte[] Bytes;
        public List<string> Errors = new();
        public int LayerCount;
    }

    public static BakeOutcome WriteForMap(string unityProjectRoot, string mapName)
    {
        string info0 = L2DecoTerrainInfo0Reader.TerrainInfo0Path(unityProjectRoot, mapName);
        L2DecoTerrainInfo0Reader.TerrainMeta meta = L2DecoTerrainInfo0Reader.Load(mapName, info0);

        BakeOutcome outcome;
        try
        {
            L2DecoTileFile tile = BuildTile(unityProjectRoot, mapName, meta);
            outcome = WriteTile(unityProjectRoot, mapName, tile, meta.DecoLayers?.Count ?? 0);
        }
        catch (Exception ex)
        {
            outcome = RemapMasksOnExistingArchive(unityProjectRoot, mapName, ex.Message);
            if (!outcome.Ok)
                return Fail(mapName + ": " + ex.Message);
        }

        if (!outcome.Ok)
        {
            BakeOutcome remap = RemapMasksOnExistingArchive(unityProjectRoot, mapName, string.Join("\n", outcome.Errors));
            if (remap.Ok)
                return remap;
        }

        return outcome;
    }

    static BakeOutcome WriteTile(string unityProjectRoot, string mapName, L2DecoTileFile tile, int officialDecoLayers)
    {
        if (officialDecoLayers > 0 && (tile.Layers == null || tile.Layers.Length != officialDecoLayers))
        {
            return Fail(mapName + ": parsed " + officialDecoLayers + " DecoLayers but prepared "
                + (tile.Layers == null ? 0 : tile.Layers.Length) + " layer(s)");
        }

        L2DecoArchiveResult result = L2DecoLayerArchive.Write(tile);
        var outcome = new BakeOutcome
        {
            Ok = result.Ok,
            Bytes = result.Bytes,
            Errors = result.Errors,
            LayerCount = tile.Layers == null ? 0 : tile.Layers.Length,
        };

        if (!outcome.Ok)
            return outcome;

        if (officialDecoLayers > 0)
        {
            if (!L2DecoLayerArchive.TryRead(result.Bytes, out L2DecoTileFile roundTrip, out string readError))
                return Fail(mapName + ": " + readError);
            if (roundTrip.Layers == null || roundTrip.Layers.Length != officialDecoLayers)
            {
                return Fail(mapName + ": archive contains "
                    + (roundTrip.Layers == null ? 0 : roundTrip.Layers.Length)
                    + " layer(s) but metadata declares " + officialDecoLayers);
            }
        }

        string dir = Path.Combine(unityProjectRoot, "Assets", "Resources", "Data", "Maps", mapName);
        Directory.CreateDirectory(dir);
        string outPath = Path.Combine(dir, mapName + FileSuffix);
        File.WriteAllBytes(outPath, result.Bytes);
        return outcome;
    }

    static BakeOutcome RemapMasksOnExistingArchive(string unityProjectRoot, string mapName, string reason)
    {
        string outPath = Path.Combine(unityProjectRoot, "Assets", "Resources", "Data", "Maps", mapName, mapName + FileSuffix);
        if (!File.Exists(outPath))
            return Fail(mapName + ": full bake failed (" + reason + ") and no existing " + FileSuffix);

        byte[] raw = File.ReadAllBytes(outPath);
        if (!L2DecoLayerArchive.TryRead(raw, out L2DecoTileFile tile, out string error))
            return Fail(mapName + ": " + error);

        bool changed = false;
        if (tile.Layers != null)
        {
            for (int i = 0; i < tile.Layers.Length; i++)
            {
                L2DecoLayerInput layer = tile.Layers[i];
                if (layer == null)
                    continue;
                changed |= TryReloadMask(unityProjectRoot, mapName, i, layer.DensityRef,
                    ref layer.DensityWidth, ref layer.DensityHeight, ref layer.DensityAlpha, "DensityMap");
                if (!string.IsNullOrEmpty(layer.ScaleRef))
                {
                    changed |= TryReloadMask(unityProjectRoot, mapName, i, layer.ScaleRef,
                        ref layer.ScaleWidth, ref layer.ScaleHeight, ref layer.ScaleAlpha, "ScaleMap");
                }
            }
        }

        if (!changed)
            return Fail(mapName + ": mask remap made no changes (" + reason + ")");

        return WriteTile(unityProjectRoot, mapName, tile, tile.Layers?.Length ?? 0);
    }

    static bool TryReloadMask(
        string unityProjectRoot,
        string mapName,
        int layerIndex,
        string textureRef,
        ref int width,
        ref int height,
        ref byte[] mask,
        string kind)
    {
        if (string.IsNullOrEmpty(textureRef))
            return false;
        try
        {
            byte[] fresh = null;
            int w = 0;
            int h = 0;
            ReadGrayscaleMaskFile(unityProjectRoot, mapName, layerIndex, kind, textureRef, out w, out h, out fresh);
            if (mask != null && fresh.Length == mask.Length)
            {
                bool same = true;
                for (int i = 0; i < mask.Length; i++)
                {
                    if (mask[i] != fresh[i])
                    {
                        same = false;
                        break;
                    }
                }

                if (same)
                    return false;
            }

            width = w;
            height = h;
            mask = fresh;
            return true;
        }
        catch
        {
            return false;
        }
    }

    static BakeOutcome Fail(string message)
    {
        return new BakeOutcome { Ok = false, Errors = new List<string> { message } };
    }

    public static L2DecoTileFile BuildTile(
        string unityProjectRoot, string mapName, L2DecoTerrainInfo0Reader.TerrainMeta meta)
    {
        var tile = new L2DecoTileFile();
        tile.TileId = mapName;
        tile.OriginX = meta.OriginX;
        tile.OriginY = meta.OriginY;
        tile.OriginZ = meta.OriginZ;
        tile.ScaleX = meta.ScaleX;
        tile.ScaleY = meta.ScaleY;
        tile.ScaleZ = meta.ScaleZ;
        tile.QuadsX = L2DecoTerrainInfo0Reader.QuadVisibilityBitmapSide;
        tile.QuadsY = L2DecoTerrainInfo0Reader.QuadVisibilityBitmapSide;
        tile.SectorQuads = L2DecoTileFile.Ue2TerrainSectorSizeDefault;
        tile.DecoLayerOffsetUu = 0f;
        tile.VisibilityWords = meta.QuadVisibilityWords;

        var layers = new List<L2DecoLayerInput>();
        if (meta.DecoLayers != null)
        {
            for (int i = 0; i < meta.DecoLayers.Count; i++)
                layers.Add(BuildLayer(unityProjectRoot, mapName, i, meta.DecoLayers[i]));
        }

        tile.Layers = layers.ToArray();
        return tile;
    }

    static L2DecoLayerInput BuildLayer(
        string unityProjectRoot, string mapName, int index, L2DecoTerrainInfo0Reader.DecoLayerMeta source)
    {
        var layer = new L2DecoLayerInput();
        if (source == null)
            return layer;

        layer.ShowOnTerrain = source.ShowOnTerrain;
        layer.HasShowOnTerrain = source.HasShowOnTerrain;
        layer.AlignToTerrain = source.AlignToTerrain;
        layer.HasAlign = source.HasAlign;
        layer.RandomYaw = source.RandomYaw;
        layer.HasRandomYaw = source.HasRandomYaw;
        layer.ShowOnInvisibleTerrain = source.ShowOnInvisibleTerrain;
        layer.HasShowOnInvisible = source.HasShowOnInvisible;
        layer.LitDirectional = source.LitDirectional;
        layer.DisregardTerrainLighting = source.DisregardTerrainLighting;
        layer.ForceRender = source.ForceRender;
        layer.DrawOrder = (byte)Math.Clamp(source.DrawOrder, 0, 255);
        layer.HasDrawOrder = source.HasDrawOrder;
        layer.Seed = source.Seed;
        layer.HasSeed = source.HasSeed;
        layer.MaxPerQuad = source.HasMaxPerQuad ? source.MaxPerQuad : -1;
        layer.HasMaxPerQuad = source.HasMaxPerQuad;
        layer.FadeMinUu = source.FadeMinUu;
        layer.FadeMaxUu = source.FadeMaxUu;
        layer.HasFade = source.HasFade;
        layer.DensityMin = source.DensityMin;
        layer.DensityMax = source.DensityMax;
        layer.HasDensity = source.HasDensity;
        layer.ScaleXMin = source.ScaleXMin;
        layer.ScaleXMax = source.ScaleXMax;
        layer.ScaleYMin = source.ScaleYMin;
        layer.ScaleYMax = source.ScaleYMax;
        layer.ScaleZMin = source.ScaleZMin;
        layer.ScaleZMax = source.ScaleZMax;
        layer.HasScale = source.HasScale;
        layer.MeshRef = source.StaticMeshRef ?? string.Empty;
        layer.DensityRef = source.DensityMapRef ?? string.Empty;
        layer.ScaleRef = source.ScaleMapRef ?? string.Empty;
        layer.ColorRef = source.ColorMapRef ?? string.Empty;
        layer.MeshResourcePath = ResolveMeshResource(unityProjectRoot, mapName, index, layer.MeshRef);

        if (!string.IsNullOrEmpty(layer.DensityRef))
        {
            try
            {
                ReadGrayscaleMaskFile(
                    unityProjectRoot, mapName, index, "DensityMap", layer.DensityRef,
                    out layer.DensityWidth, out layer.DensityHeight, out layer.DensityAlpha);
            }
            catch (Exception ex)
            {
                throw new InvalidDataException(
                    "[Interlude deco] " + mapName + " layer " + index + ": DensityMap " + ex.Message, ex);
            }
        }

        if (!string.IsNullOrEmpty(layer.ScaleRef))
        {
            ReadGrayscaleMaskFile(
                unityProjectRoot, mapName, index, "ScaleMap", layer.ScaleRef,
                out layer.ScaleWidth, out layer.ScaleHeight, out layer.ScaleAlpha);
        }

        if (!string.IsNullOrEmpty(layer.ColorRef))
        {
            ReadColorFile(
                unityProjectRoot, mapName, index, layer.ColorRef,
                out layer.ColorWidth, out layer.ColorHeight, out layer.ColorRgba);
        }

        return layer;
    }

    public static void ReadGrayscaleMaskFile(
        string unityProjectRoot,
        string mapName,
        int layerIndex,
        string kind,
        string textureRef,
        out int width,
        out int height,
        out byte[] mask)
    {
        width = 0;
        height = 0;
        mask = null;
        string png = L2DecoMapReader.ResolvePngOnDisk(unityProjectRoot, textureRef);
        if (string.IsNullOrEmpty(png))
        {
            throw new FileNotFoundException(
                "[Interlude deco] " + mapName + " layer " + layerIndex + ": " + kind + " PNG missing for " + textureRef);
        }

        mask = L2DecoMapPngIo.ReadGrayscaleMaskFile(
            png, mapName + " layer " + layerIndex + " " + kind, out width, out height);
    }

    static void ReadColorFile(
        string unityProjectRoot,
        string mapName,
        int layerIndex,
        string textureRef,
        out int width,
        out int height,
        out byte[] rgba)
    {
        width = 0;
        height = 0;
        rgba = null;
        string png = L2DecoMapReader.ResolvePngOnDisk(unityProjectRoot, textureRef);
        if (string.IsNullOrEmpty(png))
        {
            throw new FileNotFoundException(
                "[Interlude deco] " + mapName + " layer " + layerIndex + ": ColorMap PNG missing for " + textureRef);
        }

        rgba = L2DecoMapPngIo.ReadRgbaTopDown(png, out width, out height);
    }

    static string ResolveMeshResource(string unityProjectRoot, string mapName, int index, string meshRef)
    {
        if (string.IsNullOrEmpty(meshRef) || meshRef.IndexOf("None", StringComparison.Ordinal) >= 0)
            return string.Empty;

        string[] parts = L2DecoTextureRefs.SplitPackageRef(meshRef);
        if (parts == null || parts.Length < 2)
            return string.Empty;

        string fbxRel = "Assets/Resources/Data/StaticMeshes/" + parts[0] + "/" + parts[1] + ".fbx";
        string fbxResolved = L2AssetPathCase.Resolve(unityProjectRoot, fbxRel, out bool fbxExists);
        string prefabRel = "Assets/Resources/Data/StaticMeshes/" + parts[0] + "/Prefab/" + parts[1] + ".prefab";
        string prefabResolved = L2AssetPathCase.Resolve(unityProjectRoot, prefabRel, out bool prefabExists);

        string chosenRel = prefabExists ? prefabResolved : (fbxExists ? fbxResolved : null);
        if (string.IsNullOrEmpty(chosenRel))
            return string.Empty;

        const string prefix = "Assets/Resources/";
        string rel = chosenRel.Replace('\\', '/');
        if (!rel.StartsWith(prefix, StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                "[Interlude deco] " + mapName + " layer " + index + ": StaticMesh is outside Resources " + rel);
        }

        string resource = rel.Substring(prefix.Length);
        int dot = resource.LastIndexOf('.');
        if (dot > 0)
            resource = resource.Substring(0, dot);
        return resource;
    }
}

/// <summary>PNG decode for domain bake (ImageSharp when linked from CLI/tests).</summary>
public static class L2DecoMapPngIo
{
    public delegate byte[] ReadAllBytes(string path);

    public static ReadAllBytes ReadFileBytes = File.ReadAllBytes;

    public static byte[] ReadGrayscaleMaskFile(string pngPath, string context, out int width, out int height)
    {
        byte[] png = ReadFileBytes(pngPath);
        return DecodePngGrayscaleMask(png, context, out width, out height);
    }

    public static byte[] ReadRgbaTopDown(string pngPath, out int width, out int height)
    {
        byte[] png = ReadFileBytes(pngPath);
        return DecodePngRgbaTopDown(png, pngPath, out width, out height);
    }

    static byte[] DecodePngGrayscaleMask(byte[] png, string context, out int width, out int height)
    {
        if (!L2DecoMapPngCodec.TryDecodeRgba(png, out width, out height, out byte[] rgba))
            throw new InvalidDataException("[Interlude deco] " + context + ": not a readable PNG");

        return L2DecoMapReader.PackTopDownGrayscaleMask(width, height, rgba, 0, context);
    }

    static byte[] DecodePngRgbaTopDown(byte[] png, string context, out int width, out int height)
    {
        if (!L2DecoMapPngCodec.TryDecodeRgba(png, out width, out height, out byte[] rgba))
            throw new InvalidDataException("[Interlude deco] " + context + ": not a readable PNG");

        return L2DecoMapReader.PackTopDownRgba(width, height, rgba, 0, context);
    }
}