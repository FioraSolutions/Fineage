using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Refs #3021 PR1 — shrink-only sword-marker backlog until Mac rebake (PR2).
/// Mirrors scripts/check-weapon-prefab-marker-baseline.py so CI cannot accept new weapon prefabs
/// or an allowlist that grows.
/// </summary>
public sealed class WeaponPrefabMarkerBaseline3021EditModeTests
{
    const int ExpectedDegenerateCount = 342;
    const int ExpectedMissingMarkersCount = 5;
    const string PrefabFolder = "Assets/Resources/Data/Animations/LineageWeapons";

    static string BaselinePath =>
        Path.GetFullPath(Path.Combine(Application.dataPath, "../../scripts/weapon-prefab-shrunk-markers-baseline.txt"));

    [Test]
    public void Shrink_only_baseline_counts_match_pr1_inventory()
    {
        LoadBaseline(out HashSet<string> degenerate, out HashSet<string> missing);
        Assert.AreEqual(ExpectedDegenerateCount, degenerate.Count);
        Assert.AreEqual(ExpectedMissingMarkersCount, missing.Count);
        Assert.IsFalse(degenerate.Overlaps(missing));
    }

    [Test]
    public void Every_weapon_prefab_is_listed_until_pr2_rebake()
    {
        LoadBaseline(out HashSet<string> degenerate, out HashSet<string> missing);
        HashSet<string> allowed = new HashSet<string>(degenerate);
        allowed.UnionWith(missing);

        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { PrefabFolder });
        var orphans = new List<string>();
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (!path.EndsWith("_wp.prefab"))
                continue;
            string stem = Path.GetFileNameWithoutExtension(path);
            if (!allowed.Contains(stem))
                orphans.Add(stem);
        }

        Assert.IsEmpty(
            orphans,
            "weapon prefab(s) not in shrink-only baseline (list only shrinks after PR2 rebake): "
            + string.Join(", ", orphans));
    }

    [Test]
    public void Missing_markers_section_prefabs_lack_both_sword_markers()
    {
        LoadBaseline(out _, out HashSet<string> missing);
        foreach (string stem in missing)
        {
            string path = PrefabFolder + "/" + stem + ".prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(prefab, path);
            Assert.IsNull(prefab.transform.Find(WeaponSwordMarkerBake.SwordTipName), stem);
            Assert.IsNull(prefab.transform.Find(WeaponSwordMarkerBake.SwordBaseName), stem);
        }
    }

    [Test]
    public void Degenerate_infinity_bow_prefab_span_is_shrunk_on_disk()
    {
        const string stem = "the_bow_of_hero_m00_wp";
        string path = PrefabFolder + "/" + stem + ".prefab";
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        Assert.IsNotNull(prefab);

        MeshFilter mf = prefab.GetComponent<MeshFilter>();
        Assert.IsNotNull(mf);
        Assert.IsNotNull(mf.sharedMesh);

        Transform tip = prefab.transform.Find(WeaponSwordMarkerBake.SwordTipName);
        Transform bladeBase = prefab.transform.Find(WeaponSwordMarkerBake.SwordBaseName);
        Assert.IsNotNull(tip);
        Assert.IsNotNull(bladeBase);

        float bakedSpan = Vector3.Distance(tip.localPosition, bladeBase.localPosition);
        Assert.Less(bakedSpan, 0.05f, "PR1 on-disk prefab still has mis-baked markers until PR2 rebake");

        Assert.IsTrue(
            WeaponSwordMarkerBake.TryDominantAxisBoundsLocal(
                mf.sharedMesh.bounds,
                out _,
                out _,
                out float meshSpan));
        Assert.Greater(meshSpan / Mathf.Max(bakedSpan, 1e-6f), 10f, "mesh span should dwarf baked marker span pre-rebake");
    }

    static void LoadBaseline(out HashSet<string> degenerate, out HashSet<string> missing)
    {
        Assert.IsTrue(File.Exists(BaselinePath), BaselinePath);
        string section = "degenerate";
        degenerate = new HashSet<string>();
        missing = new HashSet<string>();
        foreach (string raw in File.ReadAllLines(BaselinePath))
        {
            string line = raw.Trim();
            if (string.IsNullOrEmpty(line) || line.StartsWith("#"))
            {
                if (line.StartsWith("# section:"))
                    section = line.Substring("# section:".Length).Trim();
                continue;
            }

            string stem = line;
            if (section == "missing_markers")
                missing.Add(stem);
            else
                degenerate.Add(stem);
        }
    }
}