using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Fineage.TerrainBsp
{
    /// <summary>
    /// Provenance stamp written next to every baked Brushes_Mesh.asset
    /// (Brushes_Mesh.stamp.txt in the tile folder): SHA-256 of the carver +
    /// material-resolver + builder-geometry sources (so ANY algorithm edit
    /// reddens the guard without a manual version bump), the hash of the
    /// exact ordered brush list the mesh was carved from, and that order.
    /// A bake whose stamp is missing or does not match the current Meta dump
    /// or algorithm sources is stale by construction; the EditMode guard
    /// (BrushBakeStampGuardEditModeTests) fails it by tile id and asset path
    /// and the rebake menu rewrites it through the current carver.
    /// </summary>
    public static class L2BspBrushBakeStamp
    {
        public const string StampFileName = "Brushes_Mesh.stamp.txt";
        public const string FormatMarker = "fineage-brush-bake-stamp v2";

        /// <summary>
        /// Bumped when <see cref="L2BrushBspWindingPolicy"/> or
        /// <see cref="L2BrushBspFaceEmitter"/> changes winding emission (#1855).
        /// Committed bakes without this version are stale until rebake (PR 2).
        /// </summary>
        public const int WindingEmitterVersion = 1;

        /// <summary>Algorithm sources whose SHA-256 pins the bake (project-relative, forward slashes).</summary>
        public static readonly string[] AlgorithmSourcePaths =
        {
            "Assets/Scripts/Fineage.TerrainBsp/L2BspCsgCarver.cs",
            "Assets/Scripts/Fineage.TerrainBsp/L2BspBrushModels.cs",
            "Assets/Scripts/Fineage.TerrainBsp/L2BspPolyFlags.cs",
            "Assets/Scripts/Fineage.TerrainBsp/L2T3DBrushParser.cs",
            "Assets/Scripts/Tools/Terrain/Builder/L2BrushBuilder.MaterialResolver.cs",
            "Assets/Scripts/Tools/Terrain/Builder/L2BrushBuilder.Helpers.cs",
            "Assets/Scripts/Fineage.Game/Rendering/L2BrushTexCoords.cs",
            "Assets/Scripts/Tools/Terrain/Builder/L2BrushBspWindingPolicy.cs",
            "Assets/Scripts/Tools/Terrain/Builder/L2BrushBspFaceEmitter.cs",
        };

        public sealed class Stamp
        {
            public string AlgorithmSha256;
            public string BrushesSha256;
            public int BrushCount;
            public int SubtractBrushCount;
            public string CsgOrder;
            public int WindingEmitterVersion;
        }

        /// <summary>SHA-256 over the concatenated algorithm sources (path + content), in listed order.</summary>
        public static string ComputeAlgorithmSha256(string projectRootAbsolute)
        {
            if (string.IsNullOrEmpty(projectRootAbsolute))
                throw new ArgumentException("project root is empty", nameof(projectRootAbsolute));
            var sb = new StringBuilder();
            foreach (string rel in AlgorithmSourcePaths)
            {
                string abs = Path.GetFullPath(Path.Combine(projectRootAbsolute, rel.Replace('/', Path.DirectorySeparatorChar)));
                if (!File.Exists(abs))
                    throw new InvalidDataException("[BrushStamp] algorithm source missing at '" + abs
                        + "' (expected '" + rel + "'); the bake cannot be stamped");
                sb.Append(rel).Append('\n');
                sb.Append(File.ReadAllText(abs)).Append('\n');
            }
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString()));
                var hex = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                    hex.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                return hex.ToString();
            }
        }

        /// <summary>Exact ordered brush identity: name + CsgOper + poly count + first poly texture, file order.</summary>
        public static string ComputeBrushesSha256(IReadOnlyList<L2BspBrush> brushes)
        {
            if (brushes == null)
                throw new ArgumentNullException(nameof(brushes));
            var sb = new StringBuilder();
            for (int i = 0; i < brushes.Count; i++)
            {
                L2BspBrush b = brushes[i];
                if (b == null)
                    throw new InvalidOperationException("brush[" + i + "] is null; cannot stamp the bake");
                string firstTex = b.polygons != null && b.polygons.Length > 0 && b.polygons[0] != null
                    ? b.polygons[0].texture ?? ""
                    : "";
                sb.Append(i).Append('|')
                  .Append(b.name ?? "").Append('|')
                  .Append(b.csgOper ?? "").Append('|')
                  .Append(b.polygons != null ? b.polygons.Length.ToString(CultureInfo.InvariantCulture) : "0").Append('|')
                  .Append(firstTex).Append('\n');
            }
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString()));
                var hex = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                    hex.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                return hex.ToString();
            }
        }

        public static Stamp BuildStamp(IReadOnlyList<L2BspBrush> brushes, string projectRootAbsolute)
        {
            if (brushes == null)
                throw new ArgumentNullException(nameof(brushes));
            var stamp = new Stamp
            {
                AlgorithmSha256 = ComputeAlgorithmSha256(projectRootAbsolute),
                BrushesSha256 = ComputeBrushesSha256(brushes),
                BrushCount = brushes.Count,
                CsgOrder = BuildCsgOrder(brushes),
            };
            int subs = 0;
            for (int i = 0; i < brushes.Count; i++)
                if (brushes[i] != null && string.Equals(brushes[i].csgOper, L2BspCsgCarver.CsgSubtract, StringComparison.Ordinal))
                    subs++;
            stamp.SubtractBrushCount = subs;
            stamp.WindingEmitterVersion = WindingEmitterVersion;
            return stamp;
        }

        static string BuildCsgOrder(IReadOnlyList<L2BspBrush> brushes)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < brushes.Count; i++)
            {
                L2BspBrush b = brushes[i];
                if (b == null)
                    throw new InvalidOperationException("brush[" + i + "] is null; cannot stamp the bake");
                if (sb.Length > 0) sb.Append(',');
                sb.Append(b.name ?? "").Append(':').Append(b.csgOper ?? "");
            }
            return sb.ToString();
        }

        public static string Format(Stamp stamp)
        {
            if (stamp == null)
                throw new ArgumentNullException(nameof(stamp));
            if (string.IsNullOrEmpty(stamp.AlgorithmSha256))
                throw new InvalidDataException("[BrushStamp] stamp has no algorithmSha256; build it with BuildStamp");
            return FormatMarker + "\n"
                + "algorithmSha256=" + stamp.AlgorithmSha256 + "\n"
                + "brushesSha256=" + stamp.BrushesSha256 + "\n"
                + "brushCount=" + stamp.BrushCount.ToString(CultureInfo.InvariantCulture) + "\n"
                + "subtractBrushCount=" + stamp.SubtractBrushCount.ToString(CultureInfo.InvariantCulture) + "\n"
                + "csgOrder=" + stamp.CsgOrder + "\n"
                + "windingEmitterVersion=" + stamp.WindingEmitterVersion.ToString(CultureInfo.InvariantCulture) + "\n";
        }

        public static Stamp Parse(string text, string stampPath)
        {
            if (string.IsNullOrEmpty(text))
                throw new InvalidDataException("bake stamp '" + stampPath + "' is empty");
            string[] lines = text.Split('\n');
            if (lines.Length == 0 || !string.Equals(lines[0].Trim(), FormatMarker, StringComparison.Ordinal))
                throw new InvalidDataException("bake stamp '" + stampPath + "' does not start with '" + FormatMarker + "'");
            var stamp = new Stamp();
            bool sawAlgo = false, sawHash = false;
            for (int i = 1; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0) continue;
                int eq = line.IndexOf('=');
                if (eq < 0)
                    throw new InvalidDataException("bake stamp '" + stampPath + "' line " + (i + 1) + " has no '=': '" + line + "'");
                string key = line.Substring(0, eq);
                string value = line.Substring(eq + 1);
                switch (key)
                {
                    case "algorithmSha256":
                        stamp.AlgorithmSha256 = value;
                        sawAlgo = true;
                        break;
                    case "brushesSha256":
                        stamp.BrushesSha256 = value;
                        sawHash = true;
                        break;
                    case "brushCount":
                        stamp.BrushCount = int.Parse(value, CultureInfo.InvariantCulture);
                        break;
                    case "subtractBrushCount":
                        stamp.SubtractBrushCount = int.Parse(value, CultureInfo.InvariantCulture);
                        break;
                    case "csgOrder":
                        stamp.CsgOrder = value;
                        break;
                    case "windingEmitterVersion":
                        stamp.WindingEmitterVersion = int.Parse(value, CultureInfo.InvariantCulture);
                        break;
                    default:
                        throw new InvalidDataException("bake stamp '" + stampPath + "' has unknown key '" + key + "'");
                }
            }
            if (!sawAlgo || string.IsNullOrEmpty(stamp.AlgorithmSha256))
                throw new InvalidDataException("bake stamp '" + stampPath + "' has no algorithmSha256");
            if (!sawHash || string.IsNullOrEmpty(stamp.BrushesSha256))
                throw new InvalidDataException("bake stamp '" + stampPath + "' has no brushesSha256");
            return stamp;
        }

        /// <summary>Writes the stamp; returns its project-relative asset path.</summary>
        public static string Write(string tileAssetFolder, Stamp stamp, string projectRootAbsolute)
        {
            if (string.IsNullOrEmpty(tileAssetFolder))
                throw new ArgumentException("tile asset folder is empty", nameof(tileAssetFolder));
            string absFolder = Path.GetFullPath(Path.Combine(projectRootAbsolute, tileAssetFolder));
            string absPath = Path.Combine(absFolder, StampFileName);
            File.WriteAllText(absPath, Format(stamp), new UTF8Encoding(false));
            return tileAssetFolder.TrimEnd('/') + "/" + StampFileName;
        }

        /// <summary>
        /// Null when the committed bake matches the current Meta dump and
        /// algorithm sources; otherwise the concrete reason it is stale
        /// (missing stamp, algorithm hash mismatch, brush hash/order mismatch).
        /// Throws only on unreadable files.
        /// </summary>
        public static string StaleReason(string tileAssetFolder, IReadOnlyList<L2BspBrush> currentBrushes, string projectRootAbsolute)
        {
            if (currentBrushes == null)
                throw new ArgumentNullException(nameof(currentBrushes));
            string absFolder = Path.GetFullPath(Path.Combine(projectRootAbsolute, tileAssetFolder));
            string stampPath = Path.Combine(absFolder, StampFileName);
            string meshPath = Path.Combine(absFolder, "Brushes_Mesh.asset");
            if (!File.Exists(meshPath))
                return "Brushes_Mesh.asset missing at '" + meshPath + "'";
            if (!File.Exists(stampPath))
                return "no bake stamp at '" + stampPath + "' (bake predates stamping); rebake tile '" + Path.GetFileName(tileAssetFolder) + "'";
            Stamp stamp = Parse(File.ReadAllText(stampPath), stampPath);
            if (stamp.WindingEmitterVersion != WindingEmitterVersion)
                return "stamp windingEmitterVersion=" + stamp.WindingEmitterVersion + " at '" + stampPath
                    + "' != current " + WindingEmitterVersion
                    + " (winding/emitter policy changed since the bake; rebake tile '"
                    + Path.GetFileName(tileAssetFolder) + "')";
            string currentAlgo = ComputeAlgorithmSha256(projectRootAbsolute);
            if (!string.Equals(stamp.AlgorithmSha256, currentAlgo, StringComparison.Ordinal))
                return "stamp algorithmSha256=" + stamp.AlgorithmSha256 + " at '" + stampPath
                    + "' != current algorithm hash " + currentAlgo
                    + " (carver/resolver/builder sources changed since the bake)";
            Stamp current = BuildStamp(currentBrushes, projectRootAbsolute);
            if (!string.Equals(stamp.BrushesSha256, current.BrushesSha256, StringComparison.Ordinal))
                return "stamp brushesSha256=" + stamp.BrushesSha256 + " at '" + stampPath
                    + "' != current Meta dump hash " + current.BrushesSha256
                    + " (brushes changed since the bake)";
            if (!string.Equals(stamp.CsgOrder ?? "", current.CsgOrder, StringComparison.Ordinal))
                return "stamp csgOrder at '" + stampPath + "' != current dump order (CSG order changed since the bake)";
            return null;
        }
    }
}
