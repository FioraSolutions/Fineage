using System.Collections.Generic;
using System.IO;
using System.Globalization;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Every texture referenced by a committed UE2 AlphaTest material must preserve mip coverage
/// against <c>AlphaRef / 255</c> in the importer meta, matching <see cref="L2AlphaTestReferenceIndex"/>.
/// </summary>
public sealed class AlphaCutoutMipReferenceEditModeTests
{
    const string TextureIndexRelative = "Assets/StreamingAssets/Data/Meta/Materials/ue2-texture-index.tsv";

    [Test]
    public void Cutout_textures_committed_meta_matches_alpha_ref_from_props()
    {
        string indexPath = Path.Combine(Application.dataPath, "..", TextureIndexRelative);
        indexPath = Path.GetFullPath(indexPath);
        Assert.IsTrue(File.Exists(indexPath), "missing " + TextureIndexRelative);

        int checkedTextures = 0;
        var failures = new List<string>();
        foreach (string line in File.ReadAllLines(indexPath))
        {
            if (line.StartsWith("name\t") || line.Length == 0)
                continue;
            string[] cells = line.Split('\t');
            if (cells.Length < 3)
                continue;
            string assetPath = "Assets/Resources/" + cells[2] + ".png";
            if (!L2AlphaTestReferenceIndex.TryGet(assetPath, out float reference))
                continue;

            checkedTextures++;
            string metaPath = assetPath + ".meta";
            if (!TryReadMetaAlphaRef(metaPath, out float metaRef, out bool metaPreserve))
            {
                failures.Add(assetPath + ": committed .meta has no mipmaps.alphaTestReferenceValue");
                continue;
            }

            if (Mathf.Abs(metaRef - reference) > 1e-5f)
            {
                failures.Add(assetPath + ": alphaTestReferenceValue " + metaRef.ToString(CultureInfo.InvariantCulture)
                    + " != AlphaRef/255 " + reference.ToString(CultureInfo.InvariantCulture));
            }

            bool wantPreserve = L2AlphaTestReferenceIndex.PreservesCoverage(reference);
            var importer = (TextureImporter)AssetImporter.GetAtPath(assetPath);
            if (importer == null)
            {
                failures.Add(assetPath + ": missing TextureImporter");
                continue;
            }

            if (importer.mipMapsPreserveCoverage != wantPreserve || metaPreserve != wantPreserve)
            {
                failures.Add(assetPath + ": mipMapsPreserveCoverage meta=" + metaPreserve + " importer="
                    + importer.mipMapsPreserveCoverage + " expected " + wantPreserve
                    + " (AlphaRef " + Mathf.RoundToInt(reference * 255f) + ")");
            }
        }

        Assert.IsEmpty(failures,
            "cutout mip reference drift (first 25):\n" + string.Join("\n", failures.GetRange(0, System.Math.Min(25, failures.Count))));
        Assert.Greater(checkedTextures, 0, "expected cutout textures from " + TextureIndexRelative);
    }

    static bool TryReadMetaAlphaRef(string metaPath, out float value, out bool preserveCoverage)
    {
        value = 0f;
        preserveCoverage = false;
        string full = Path.Combine(Application.dataPath, "..", metaPath);
        full = Path.GetFullPath(full);
        if (!File.Exists(full))
            return false;
        bool inMipmaps = false;
        bool gotRef = false;
        foreach (string line in File.ReadLines(full))
        {
            if (line.StartsWith("  mipmaps:"))
            {
                inMipmaps = true;
                continue;
            }
            if (inMipmaps && !line.StartsWith("    "))
                break;
            const string refKey = "    alphaTestReferenceValue:";
            if (inMipmaps && line.StartsWith(refKey))
            {
                gotRef = float.TryParse(line.Substring(refKey.Length).Trim(),
                    NumberStyles.Float, CultureInfo.InvariantCulture, out value);
            }
            const string covKey = "    mipMapsPreserveCoverage:";
            if (inMipmaps && line.StartsWith(covKey))
            {
                string tail = line.Substring(covKey.Length).Trim();
                preserveCoverage = tail == "1";
            }
        }
        return gotRef;
    }
}