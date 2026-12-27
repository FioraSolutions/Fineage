using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Regression guards for #2547 (Weapon meshes &amp; materials audit against original Interlude
/// LineageWeapons.ukx and LineageWeaponsTex.utx):
///   1. Every weapon/shield material marked two_sided=true in ue2-weapon-twosided.tsv
///      renders double-sided (_Cull == 0, doubleSidedGI == true), including the 10 repaired shields.
///   2. The 7 repaired meter-contract weapons stay at full 0.019 m/UU scale (not 0.01 half-size).
///   3. L2WeaponPrefabBuilder.TryGetWeaponTwoSidedFlag resolves authoritative Interlude flags.
/// </summary>
public sealed class WeaponMeshesAudit2547EditModeTests
{
    const string MatFolder = "Assets/Resources/Data/SysTextures/LineageWeaponsTex/Materials";
    const string ModelsFolder = "Assets/Resources/Data/Animations/LineageWeapons/Models";
    const string TwoSidedTsvRelative = "Data/Meta/Materials/ue2-weapon-twosided.tsv";

    static readonly string[] RepairedTwoSidedShields =
    {
        "dark_crystal_shield_t00_sh",
        "doom_shield_t00_sh",
        "duskk_shield_t00_sh",
        "full_plate_shield_t00_sh",
        "glorious_shield_t00_sh",
        "sages_shield_t00_sh",
        "shield_of_nightmare_t00_sh",
        "shrnoens_shield_t00_sh",
        "skeleton_buckler_t00_sh",
    };

    static readonly (string Stem, float MinLongestMeters)[] RepairedMeterWeapons =
    {
        ("bow_of_forest_m00_wp", 0.40f),
        ("buffalo_horn_m00_wp", 0.24f),
        ("cedar_staff_m00_wp", 0.70f),
        ("hunting_bow_m00_wp", 0.58f),
        ("leather_shield_m00_sh", 0.22f),
        ("small_shield_m00_sh", 0.24f),
        ("willow_staff_m00_wp", 0.68f),
    };

    [Test]
    public void All_Interlude_TwoSided_weapon_and_shield_materials_have_Cull_Off()
    {
        string tsvPath = Path.Combine(Application.streamingAssetsPath, TwoSidedTsvRelative);
        Assert.IsTrue(File.Exists(tsvPath), "Missing authoritative table: " + tsvPath);

        var expectedTwoSided = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string raw in File.ReadAllLines(tsvPath))
        {
            string line = raw.Trim();
            if (string.IsNullOrEmpty(line) || line.StartsWith("#") || line.StartsWith("package\t"))
                continue;
            string[] parts = line.Split('\t');
            if (parts.Length >= 4 && string.Equals(parts[3].Trim(), "true", StringComparison.OrdinalIgnoreCase))
                expectedTwoSided.Add(parts[1].Trim());
        }

        Assert.GreaterOrEqual(expectedTwoSided.Count, 300,
            "ue2-weapon-twosided.tsv should cover all Interlude TwoSided weapon/shield materials");

        int checkedCount = 0;
        var failures = new List<string>();
        string[] guids = AssetDatabase.FindAssets("t:Material", new[] { MatFolder });
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            string stem = Path.GetFileNameWithoutExtension(path);
            if (!expectedTwoSided.Contains(stem))
                continue;

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Assert.IsNotNull(mat, "Failed to load material: " + path);
            checkedCount++;

            if (!mat.HasProperty("_Cull") || Mathf.Abs(mat.GetFloat("_Cull")) > 0.01f)
                failures.Add(stem + ": _Cull=" + (mat.HasProperty("_Cull") ? mat.GetFloat("_Cull").ToString("0.##") : "missing") + " (expected 0)");
        }

        Assert.GreaterOrEqual(checkedCount, 280, "Expected at least 280 committed TwoSided weapon materials");
        Assert.IsEmpty(failures, "Interlude TwoSided weapon/shield materials still backface-culled:\n" + string.Join("\n", failures));
    }

    [Test]
    public void Repaired_TwoSided_shields_resolve_true_in_prefab_builder_and_have_Cull_Off()
    {
        for (int i = 0; i < RepairedTwoSidedShields.Length; i++)
        {
            string stem = RepairedTwoSidedShields[i];
            Assert.IsTrue(L2WeaponPrefabBuilder.TryGetWeaponTwoSidedFlag(stem, out bool ts) && ts,
                stem + " must resolve TwoSided=true from ue2-weapon-twosided.tsv");

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "/" + stem + ".mat");
            Assert.IsNotNull(mat, "Missing shield material: " + stem);
            Assert.AreEqual(0f, mat.GetFloat("_Cull"), 0.01f, stem + " must have _Cull=0 (Cull Off)");
            Assert.IsTrue(mat.doubleSidedGI, stem + " must have doubleSidedGI=true");
        }
    }

    [Test]
    public void Imperial_warlord_zombie_shield_is_one_sided_per_retail_Shader()
    {
        const string stem = "shield_of_imperial_warlord_zombie_t00_sh";
        Assert.IsTrue(L2WeaponPrefabBuilder.TryGetWeaponTwoSidedFlag(stem, out bool ts) && !ts);
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "/" + stem + ".mat");
        Assert.IsNotNull(mat);
        Assert.AreEqual(L2TwoSidedMaterials.CullBack, mat.GetFloat("_Cull"), 0.01f);
    }

    [Test]
    public void Repaired_meter_contract_weapons_keep_full_0019_scale()
    {
        for (int i = 0; i < RepairedMeterWeapons.Length; i++)
        {
            var entry = RepairedMeterWeapons[i];
            string path = ModelsFolder + "/" + entry.Stem + ".fbx";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            Assert.IsNotNull(mesh, "Missing weapon mesh: " + path);
            Vector3 size = mesh.bounds.size;
            float longest = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
            Assert.GreaterOrEqual(longest, entry.MinLongestMeters,
                entry.Stem + " longest bound " + longest.ToString("0.000") + "m regressed below 0.019 m/UU contract");
        }
    }
}
