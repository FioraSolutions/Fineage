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
    const int ExpectedDegenerateCount = 331;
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
    public void Prefabs_not_in_baseline_must_have_non_degenerate_marker_span()
    {
        LoadBaseline(out HashSet<string> degenerate, out HashSet<string> missing);
        HashSet<string> backlog = new HashSet<string>(degenerate);
        backlog.UnionWith(missing);

        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { PrefabFolder });
        var badOrphans = new List<string>();
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (!path.EndsWith("_wp.prefab"))
                continue;
            string stem = Path.GetFileNameWithoutExtension(path);
            if (backlog.Contains(stem))
                continue;

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Transform tip = prefab.transform.Find(WeaponSwordMarkerBake.SwordTipName);
            Transform bladeBase = prefab.transform.Find(WeaponSwordMarkerBake.SwordBaseName);
            if (tip == null || bladeBase == null)
            {
                badOrphans.Add(stem + " (missing markers)");
                continue;
            }

            float span = Vector3.Distance(tip.localPosition, bladeBase.localPosition);
            MeshFilter mf = prefab.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null)
            {
                badOrphans.Add(stem + " (no MeshFilter for span check)");
                continue;
            }

            Assert.IsTrue(
                WeaponSwordMarkerBake.TryDominantAxisBoundsLocal(
                    mf.sharedMesh.bounds,
                    out _,
                    out _,
                    out float meshSpan));
            if (!WeaponSwordMarkerBake.ValidateBakedSpan(meshSpan, span, out string err))
                badOrphans.Add(stem + " (" + err + ")");
        }

        Assert.IsEmpty(
            badOrphans,
            "rebaked prefabs must leave the baseline; orphans still need healthy markers: "
            + string.Join(", ", badOrphans));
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
    public void Infinity_bow_prefab_marker_span_matches_mesh_within_one_percent()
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
        Assert.IsTrue(
            WeaponSwordMarkerBake.TryDominantAxisBoundsLocal(
                mf.sharedMesh.bounds,
                out _,
                out _,
                out float meshSpan));
        Assert.IsTrue(
            WeaponSwordMarkerBake.ValidateBakedSpan(meshSpan, bakedSpan, out string err),
            err);
        Assert.Greater(tip.localPosition.x, bladeBase.localPosition.x, "bow geometry tip at +X limb");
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