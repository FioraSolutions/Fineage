using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #3542: Dion market stall awnings (DS_Sh* <c>di_s_roof_t</c>, <c>Di_obj_pack*</c> <c>di_tent02</c>) must
/// resolve committed <c>_BaseMap</c> to live diffuse PNGs after texture reimports — stale guids render grey cloth.
/// </summary>
public sealed class Issue3542DionMarketAwningAlbedoEditModeTests
{
    const string CommittedIndex = "Data/Meta/Materials/staticmesh-material-committed-mat.tsv";
    const string SlotTable = "Data/Meta/World/ue2-staticmesh-material-slots.tsv";

    static readonly (string Package, string Material)[] AwningMaterials =
    {
        ("dion_sv_t", "di_s_roof_t"),
        ("dion_sv_t", "di_s_roofn_a"),
        ("dion_v_tx", "di_tent02"),
    };

    [Test]
    public void Dion_market_awning_committed_mats_resolve_albedo()
    {
        var failures = new List<string>();
        foreach (var (package, material) in AwningMaterials)
        {
            if (!L2StaticMeshMaterialRole.TryGetCommittedMatAssetPath(package, material, out string matPath))
            {
                failures.Add(package + "." + material + ": missing committed mat row");
                continue;
            }

            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!TryGetBoundAlbedo(mat, out Texture albedo, out string texPath))
            {
                failures.Add(matPath + ": no _BaseMap/_MainTex");
                continue;
            }

            if (albedo == null)
                failures.Add(matPath + ": albedo guid unresolved (grey awning)");
            else if (string.IsNullOrEmpty(texPath))
                failures.Add(matPath + ": albedo texture path empty");
        }

        Assert.IsEmpty(failures, string.Join("\n", failures));
    }

    [Test]
    public void Dion_20_22_DS_Sh01_retail_slots_include_awning_shaders()
    {
        var keys = new HashSet<string>();
        string slotPath = Path.Combine(Application.streamingAssetsPath, SlotTable);
        Assert.IsTrue(File.Exists(slotPath), "missing " + slotPath);
        foreach (string line in File.ReadAllLines(slotPath))
        {
            if (!line.StartsWith("dion_sv_s.DS_Sh01\t", System.StringComparison.Ordinal))
                continue;
            string[] cells = line.Split('\t');
            if (cells.Length < 8)
                continue;
            keys.Add(cells[6] + ":" + cells[7]);
        }

        Assert.That(keys, Does.Contain("Shader:Dion_SV_T.di_s_roof_t"));
        Assert.That(keys, Does.Contain("Shader:Dion_SV_T.di_s_roofn_a"));
    }

    [Test]
    public void All_dion_sv_t_and_dion_v_tx_committed_mats_resolve_when_png_exists()
    {
        string indexPath = Path.Combine(Application.streamingAssetsPath, CommittedIndex);
        Assert.IsTrue(File.Exists(indexPath), "missing " + indexPath);
        var failures = new List<string>();
        foreach (string line in File.ReadAllLines(indexPath))
        {
            if (line.StartsWith("package\t", System.StringComparison.Ordinal) || string.IsNullOrWhiteSpace(line))
                continue;
            string[] cells = line.Split('\t');
            if (cells.Length < 3)
                continue;
            if (cells[0] != "dion_sv_t" && cells[0] != "dion_v_tx")
                continue;
            string matPath = cells[2];
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
                continue;
            if (!TryGetBoundAlbedo(mat, out Texture albedo, out _))
                continue;
            if (albedo == null)
                failures.Add(matPath + ": unresolved albedo");
        }

        Assert.IsEmpty(failures, string.Join("\n", failures));
    }

    static bool TryGetBoundAlbedo(Material mat, out Texture tex, out string assetPath)
    {
        tex = null;
        assetPath = null;
        if (mat == null)
            return false;
        if (mat.HasProperty("_BaseMap"))
            tex = mat.GetTexture("_BaseMap");
        if (tex == null && mat.HasProperty("_MainTex"))
            tex = mat.GetTexture("_MainTex");
        if (tex == null)
            return mat.HasProperty("_BaseMap") || mat.HasProperty("_MainTex");
        assetPath = AssetDatabase.GetAssetPath(tex);
        return true;
    }
}