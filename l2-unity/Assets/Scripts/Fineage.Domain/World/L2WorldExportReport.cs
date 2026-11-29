using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;

/// <summary>Tile <c>l2_lobby</c> (a scene, not a grid map) and the world package it comes from.</summary>
public sealed class L2WorldTilePackage
{
    public string TileId;
    public string Package;
    public string DumpPath;
    public bool IsEnvPackage;

    public override string ToString() => TileId + " <- " + Package;
}

/// <summary>
/// Which original package a bake tile comes from. A grid tile <c>21_19</c> is
/// <c>maps/21_19.unr</c> (the tile id is the package name); the login lobby <c>l2_lobby</c> is
/// <c>env/Lobby.unr</c>, the only name that differs. There is no default package and no guess: a
/// tile with no dump throws naming the paths it looked for.
/// </summary>
public static class L2InterludeWorldTileCatalog
{
    public const string LobbyTileId = "l2_lobby";
    public const string LobbyPackage = "Lobby";

    static readonly Dictionary<string, L2WorldTilePackage> ByTile =
        new Dictionary<string, L2WorldTilePackage>(StringComparer.Ordinal)
        {
            { LobbyTileId, new L2WorldTilePackage { TileId = LobbyTileId, Package = LobbyPackage, IsEnvPackage = true } },
        };

    /// <summary>Dumps live under <c>l2-unity/docs/interlude-ref/world/{maps,env}</c>.</summary>
    public static string ResolveDumpPath(string repositoryRoot, string packageName, bool isEnvPackage)
    {
        if (string.IsNullOrEmpty(repositoryRoot))
            throw new ArgumentException("repository root is empty", nameof(repositoryRoot));

        string worldRoot = Path.Combine(repositoryRoot, "l2-unity", "docs", "interlude-ref", "world");
        string folder = Path.Combine(worldRoot, isEnvPackage ? "env" : "maps");
        string gz = Path.Combine(folder, packageName + ".unr.json.gz");
        if (File.Exists(gz))
            return gz;

        string plain = Path.Combine(folder, packageName + ".unr.json");
        if (File.Exists(plain))
            return plain;

        throw new FileNotFoundException(
            "no lossless dump for package " + packageName + " (looked for "
            + gz + " and " + plain + "). Run tools/interlude-extract/export_client_packages.sh",
            gz);
    }

    /// <summary>Package for a tile id; throws for a tile the table does not know.</summary>
    public static L2WorldTilePackage Resolve(string tileId, string repositoryRoot)
    {
        if (string.IsNullOrEmpty(tileId))
            throw new ArgumentException("tile id is empty", nameof(tileId));

        if (!ByTile.TryGetValue(tileId, out L2WorldTilePackage entry))
        {
            entry = new L2WorldTilePackage
            {
                TileId = tileId,
                Package = tileId,
                IsEnvPackage = false,
            };
        }

        entry.DumpPath = ResolveDumpPath(repositoryRoot, entry.Package, entry.IsEnvPackage);
        return entry;
    }
}

/// <summary>
/// Writes the committed per-export verdict report for a package:
/// <c>l2-unity/docs/interlude-ref/world/exports/&lt;package&gt;.exports.tsv.gz</c>. One row per
/// original export, so the classification is reviewable in git instead of being re-derived
/// silently at bake time. Committed gzipped to keep ~45 MB of rows at ~1.5 MB.
/// </summary>
public static class L2WorldExportReport
{
    public static readonly string[] Header =
    {
        "package", "export_index", "object_class", "object_name", "property", "reference",
        "resolution", "reason",
    };

    public const string DirectoryName = "exports";

    public static string ReportPath(string repositoryRoot, string packageName)
    {
        string world = Path.Combine(repositoryRoot, "l2-unity", "docs", "interlude-ref", "world");
        return Path.Combine(world, DirectoryName, packageName + ".exports.tsv.gz");
    }

    static string Tsv(L2WorldExportClassification record)
    {
        return string.Join("\t",
            record.Package,
            record.ExportIndex.ToString(CultureInfo.InvariantCulture),
            record.ObjectClass,
            record.Name,
            record.Property ?? string.Empty,
            record.Reference ?? string.Empty,
            record.Resolution.ToString(),
            record.Reason);
    }

    public static void Save(string path, L2WorldBakeClassificationResult result, L2WorldTerrainProvenance terrain)
    {
        if (result == null)
            throw new ArgumentNullException(nameof(result));

        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");

        using (FileStream fs = File.Create(path))
        using (var gzip = new GZipStream(fs, CompressionLevel.Optimal))
        using (var writer = new StreamWriter(gzip, new UTF8Encoding(false)))
        {
            writer.Write(Render(result, terrain));
        }
    }

    /// <summary>The exact report text a save writes; <c>--check</c> compares against it.</summary>
    public static string Render(L2WorldBakeClassificationResult result, L2WorldTerrainProvenance terrain)
    {
        if (result == null)
            throw new ArgumentNullException(nameof(result));

        var text = new StringBuilder();
        foreach (string column in Header)
            text.Append(column).Append('\t');
        text.Length -= 1;
        text.Append('\n');

        if (terrain != null)
        {
            // Provenance is the sheet the bake reads; the classifier keeps it with the rows
            // so a review sees which package owned the heightmap.
            text.Append("# terrain\t").Append(terrain.ExportIndex.ToString(CultureInfo.InvariantCulture))
                .Append('\t').Append(terrain.TerrainMapReference)
                .Append('\t').Append(terrain.TerrainMapKind)
                .Append('\t').Append(terrain.HeightBmpPath)
                .Append('\t').Append(terrain.ScaleX.ToString("0.######", CultureInfo.InvariantCulture))
                .Append('\t').Append(terrain.ScaleY.ToString("0.######", CultureInfo.InvariantCulture))
                .Append('\t').Append(terrain.ScaleZ.ToString("0.######", CultureInfo.InvariantCulture))
                .Append('\t').Append(terrain.Sectors.ToString(CultureInfo.InvariantCulture))
                .Append('\n');
        }

        text.Append("# bake-input\t").Append(result.BakeInputPresent ? "present" : "missing")
            .Append('\n');

        for (int i = 0; i < result.Records.Count; i++)
            text.Append(Tsv(result.Records[i])).Append('\n');

        for (int i = 0; i < result.InputGaps.Count; i++)
        {
            L2WorldBakeInputGap gap = result.InputGaps[i];
            text.Append("# input-gap\t")
                .Append(gap.ExportIndex.ToString(CultureInfo.InvariantCulture)).Append('\t')
                .Append(gap.ObjectClass).Append('\t')
                .Append(gap.Name).Append('\t')
                .Append(gap.Property ?? string.Empty).Append('\t')
                .Append(gap.Reason)
                .Append('\n');
        }

        return text.ToString();
    }

    /// <summary>Text of a committed report (gzip or plain), used by --check.</summary>
    public static string ReadAllText(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException("world export report is missing: " + path, path);

        using (FileStream fs = File.OpenRead(path))
        {
            int a = fs.ReadByte();
            int b = fs.ReadByte();
            fs.Position = 0;
            Stream stream = a == 0x1f && b == 0x8b ? (Stream)new GZipStream(fs, CompressionMode.Decompress) : fs;
            using (stream)
            using (var reader = new StreamReader(stream))
            {
                return reader.ReadToEnd();
            }
        }
    }

    /// <summary>
    /// Re-reads a committed report: rows keyed by export index plus the terrain and gap rows.
    /// Used by tests and by the guarded entry point that refuses a report that is not current.
    /// </summary>
    public static L2WorldExportReportFile Load(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException("world export report is missing: " + path, path);

        var file = new L2WorldExportReportFile { Path = path, Package = null };
        using (FileStream fs = File.OpenRead(path))
        {
            int a = fs.ReadByte();
            int b = fs.ReadByte();
            fs.Position = 0;
            Stream gzip = a == 0x1f && b == 0x8b ? (Stream)new GZipStream(fs, CompressionMode.Decompress) : fs;
            using (gzip)
            using (var reader = new StreamReader(gzip))
            {
                string line;
                bool headerSeen = false;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.Length == 0)
                        continue;

                    if (!headerSeen)
                    {
                        string[] columns = line.Split('\t');
                        if (string.Join("\t", columns) != string.Join("\t", Header))
                            throw new InvalidDataException("world export report header mismatch in " + path);
                        headerSeen = true;
                        continue;
                    }

                    if (line.StartsWith("# terrain\t", StringComparison.Ordinal))
                    {
                        string[] terrain = line.Split('\t');
                        if (terrain.Length < 9)
                            throw new InvalidDataException("malformed terrain row in " + path + ": " + line);
                        file.Terrain = new L2WorldTerrainProvenance
                        {
                            Package = file.Package,
                            ExportIndex = int.Parse(terrain[1], CultureInfo.InvariantCulture),
                            TerrainMapReference = terrain[2],
                            TerrainMapKind = terrain[3],
                            HeightBmpPath = terrain[4],
                            ScaleX = float.Parse(terrain[5], CultureInfo.InvariantCulture),
                            ScaleY = float.Parse(terrain[6], CultureInfo.InvariantCulture),
                            ScaleZ = float.Parse(terrain[7], CultureInfo.InvariantCulture),
                            Sectors = int.Parse(terrain[8], CultureInfo.InvariantCulture),
                        };
                        continue;
                    }

                    if (line.StartsWith("# bake-input\t", StringComparison.Ordinal))
                    {
                        file.BakeInputPresent = line.EndsWith("\tpresent", StringComparison.Ordinal);
                        continue;
                    }

                    if (line.StartsWith("# input-gap\t", StringComparison.Ordinal))
                    {
                        string[] gap = line.Split('\t');
                        if (gap.Length < 6)
                            throw new InvalidDataException("malformed input-gap row in " + path + ": " + line);
                        file.InputGaps.Add(new L2WorldBakeInputGap
                        {
                            ExportIndex = int.Parse(gap[1], CultureInfo.InvariantCulture),
                            ObjectClass = gap[2],
                            Name = gap[3],
                            Property = gap[4],
                            Reason = gap[5],
                        });
                        continue;
                    }

                    string[] parts = line.Split('\t');
                    if (parts.Length != Header.Length)
                        throw new InvalidDataException("malformed row in " + path + ": " + line);

                    var record = new L2WorldExportClassification
                    {
                        Package = parts[0],
                        ExportIndex = int.Parse(parts[1], CultureInfo.InvariantCulture),
                        ObjectClass = parts[2],
                        Name = parts[3],
                        Property = parts[4],
                        Reference = parts[5],
                        Resolution = (L2WorldExportResolution)Enum.Parse(typeof(L2WorldExportResolution), parts[6]),
                        Reason = parts[7],
                    };

                    if (file.Package == null)
                        file.Package = record.Package;
                    file.Records.Add(record);
                }
            }
        }

        if (file.Package == null)
            throw new InvalidDataException("world export report has no rows: " + path);
        if (file.Terrain != null)
            file.Terrain.Package = file.Package;
        return file;
    }
}

public sealed class L2WorldExportReportFile
{
    public string Path;
    public string Package;
    public bool BakeInputPresent = true;
    public L2WorldTerrainProvenance Terrain;
    public readonly List<L2WorldExportClassification> Records = new List<L2WorldExportClassification>();
    public readonly List<L2WorldBakeInputGap> InputGaps = new List<L2WorldBakeInputGap>();

    public L2WorldExportClassification Find(int exportIndex)
    {
        for (int i = 0; i < Records.Count; i++)
        {
            if (Records[i].ExportIndex == exportIndex)
                return Records[i];
        }

        return null;
    }

    public L2WorldExportClassification Find(string objectName)
    {
        for (int i = 0; i < Records.Count; i++)
        {
            if (string.Equals(Records[i].Name, objectName, StringComparison.Ordinal))
                return Records[i];
        }

        return null;
    }

    public int Count(L2WorldExportResolution resolution)
    {
        int n = 0;
        for (int i = 0; i < Records.Count; i++)
        {
            if (Records[i].Resolution == resolution)
                n++;
        }

        return n;
    }
}
