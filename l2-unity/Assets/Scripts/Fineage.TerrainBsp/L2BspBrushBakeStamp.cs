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
    /// (Brushes_Mesh.stamp.txt in the tile folder): carver version, the hash of the
    /// exact ordered brush list the mesh was carved from, and that order.
    /// A bake whose stamp is missing or does not match the current Meta dump is
    /// stale by construction; the EditMode guard
    /// (BrushBakeStampGuardEditModeTests) fails it by tile id and asset path and
    /// the rebake menu (Shnok/0.4.) rewrites it through the current carver.
    /// </summary>
    public static class L2BspBrushBakeStamp
    {
        /// <summary>Increment on every semantic change to L2BspCsgCarver / the merged-mesh emission in L2BrushBuilder.</summary>
        public const int CarverVersion = 1;

        public const string StampFileName = "Brushes_Mesh.stamp.txt";
        public const string FormatMarker = "fineage-brush-bake-stamp v1";

        public sealed class Stamp
        {
            public int CarverVersion;
            public string BrushesSha256;
            public int BrushCount;
            public int SubtractBrushCount;
            public string CsgOrder;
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

        public static Stamp BuildStamp(IReadOnlyList<L2BspBrush> brushes)
        {
            if (brushes == null)
                throw new ArgumentNullException(nameof(brushes));
            var stamp = new Stamp
            {
                CarverVersion = CarverVersion,
                BrushesSha256 = ComputeBrushesSha256(brushes),
                BrushCount = brushes.Count,
                CsgOrder = BuildCsgOrder(brushes),
            };
            int subs = 0;
            for (int i = 0; i < brushes.Count; i++)
                if (brushes[i] != null && string.Equals(brushes[i].csgOper, L2BspCsgCarver.CsgSubtract, StringComparison.Ordinal))
                    subs++;
            stamp.SubtractBrushCount = subs;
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
            return FormatMarker + "\n"
                + "carverVersion=" + stamp.CarverVersion.ToString(CultureInfo.InvariantCulture) + "\n"
                + "brushesSha256=" + stamp.BrushesSha256 + "\n"
                + "brushCount=" + stamp.BrushCount.ToString(CultureInfo.InvariantCulture) + "\n"
                + "subtractBrushCount=" + stamp.SubtractBrushCount.ToString(CultureInfo.InvariantCulture) + "\n"
                + "csgOrder=" + stamp.CsgOrder + "\n";
        }

        public static Stamp Parse(string text, string stampPath)
        {
            if (string.IsNullOrEmpty(text))
                throw new InvalidDataException("bake stamp '" + stampPath + "' is empty");
            string[] lines = text.Split('\n');
            if (lines.Length == 0 || !string.Equals(lines[0].Trim(), FormatMarker, StringComparison.Ordinal))
                throw new InvalidDataException("bake stamp '" + stampPath + "' does not start with '" + FormatMarker + "'");
            var stamp = new Stamp();
            bool sawVersion = false, sawHash = false;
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
                    case "carverVersion":
                        stamp.CarverVersion = int.Parse(value, CultureInfo.InvariantCulture);
                        sawVersion = true;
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
                    default:
                        throw new InvalidDataException("bake stamp '" + stampPath + "' has unknown key '" + key + "'");
                }
            }
            if (!sawVersion)
                throw new InvalidDataException("bake stamp '" + stampPath + "' has no carverVersion");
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
        /// Null when the committed bake matches the current Meta dump and carver;
        /// otherwise the concrete reason it is stale (missing stamp, old carver
        /// version, brush hash/order mismatch). Throws only on unreadable files.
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
            if (stamp.CarverVersion != CarverVersion)
                return "stamp carverVersion=" + stamp.CarverVersion + " at '" + stampPath + "' != current " + CarverVersion;
            Stamp current = BuildStamp(currentBrushes);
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
