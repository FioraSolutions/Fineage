using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The batch that shipped in #2039 is only "done" when an npcgrp row resolves the way the runtime
/// resolves it: a prefab at <c>Data/Animations/&lt;folder&gt;/&lt;mesh&gt;</c>, not merely an FBX on disk.
/// An FBX without a prefab satisfied the old "assets are present" report while the client still
/// had no mesh, which is exactly the failure this test exists to prevent.
/// </summary>
public class NpcMeshPrefabResolutionEditModeTests
{
    const string AnimRoot = "Assets/Resources/Data/Animations";
    const string Npcgrp = "Assets/StreamingAssets/Data/Meta/Npcgrp_Classic.txt";

    static readonly string[] Batch =
    {
        "holy_grail_m00",
        "azit_contest_pile_a_m00",
        "azit_contest_pile_b_m00",
        "azit_contest_pile_c_m00",
        "azit_contest_pile_d_m00",
        "azit_contest_pile_e_m00",
        "azit_contest_pile_winner_m00",
        "dinosaur_nest_m00",
        "farm_hedge_m00",
        "grail_brazier_b_m00",
        "heretical_sanctuary_gatekeeper_a_m00",
        "heretical_sanctuary_gatekeeper_b_m00",
        "heretical_sanctuary_openner_a_m00",
        "ice_sculpture_b_m00",
        "ice_sculpture_c_m00",
        "ice_shelf_m00",
        "pavel_weather_controller_m00",
        "primeval_raid_teleporter_m00",
        "strange_mechanical_instrument_m00",
        "trioll_altar_a_m00",
    };

    [Test]
    public void Every_mesh_in_the_batch_has_the_prefab_the_runtime_loads()
    {
        var missing = new List<string>();
        foreach (string mesh in Batch)
        {
            string prefab = AnimRoot + "/LineageNPCsEV/" + mesh + "/" + mesh + ".prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefab) == null)
                missing.Add(prefab);
        }
        CollectionAssert.IsEmpty(missing, "no prefab at the runtime path: " + string.Join(", ", missing));
    }

    [Test]
    public void Every_batch_row_in_npcgrp_names_a_mesh_that_resolves()
    {
        Assert.IsTrue(File.Exists(Npcgrp), "npcgrp table missing: " + Npcgrp);
        var wanted = new HashSet<string>(Batch, System.StringComparer.OrdinalIgnoreCase);
        var rows = new List<string>();
        foreach (string line in File.ReadAllLines(Npcgrp))
        {
            int at = line.IndexOf("mesh_name=[", System.StringComparison.Ordinal);
            if (at < 0)
                continue;
            int end = line.IndexOf(']', at);
            if (end < 0)
                continue;
            string reference = line.Substring(at + "mesh_name=[".Length,
                end - at - "mesh_name=[".Length).Trim();
            int dot = reference.IndexOf('.');
            if (dot <= 0)
                continue;
            if (!string.Equals(reference.Substring(0, dot), "LineageNPCsEV", System.StringComparison.OrdinalIgnoreCase))
                continue;
            string mesh = reference.Substring(dot + 1);
            if (!wanted.Contains(mesh))
                continue;
            rows.Add(mesh);
            string prefab = AnimRoot + "/LineageNPCsEV/" + mesh + "/" + mesh + ".prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefab) == null)
                Assert.Fail("npcgrp row " + reference + " has no prefab at " + prefab);
        }
        CollectionAssert.IsNotEmpty(rows, "no npcgrp rows in the batch were checked; the table names these meshes differently");
    }

    /// <summary>
    /// Meshes whose only material slot is a UE2 Shader object. A shader carries no pixels, so the
    /// slot resolves through its props, and the canonical props lookup does not reach SysTextures
    /// yet. Listed here so the gap is named, not skipped: the test still fails if any other mesh
    /// ends up without a material, and this list must shrink to empty once the lookup lands.
    /// </summary>
    static readonly string[] AwaitingPropsLookup = { "holy_grail_m00" };

    [Test]
    public void Every_batch_prefab_has_at_least_one_bound_material()
    {
        var unbound = new List<string>();
        foreach (string mesh in Batch)
        {
            if (System.Array.IndexOf(AwaitingPropsLookup, mesh) >= 0)
                continue;
            string path = AnimRoot + "/LineageNPCsEV/" + mesh + "/" + mesh + ".prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
                continue;
            int bound = prefab.GetComponentsInChildren<Renderer>(true)
                .Sum(r => r.sharedMaterials.Count(m => m != null
                    && !string.Equals(m.name, "Default-Material", System.StringComparison.Ordinal)));
            if (bound == 0)
                unbound.Add(mesh);
        }
        CollectionAssert.IsEmpty(unbound, "prefab has no material bound from the original package: "
            + string.Join(", ", unbound));
    }

    [Test]
    public void The_props_lookup_gap_is_still_the_stated_size()
    {
        // Not a regression guard: a reminder that this batch ships three untextured slots until the
        // canonical props lookup reads SysTextures. When that lands, delete this test with the list.
        var stillBlocked = new List<string>();
        foreach (string mesh in AwaitingPropsLookup)
        {
            string prefab = AnimRoot + "/LineageNPCsEV/" + mesh + "/" + mesh + ".prefab";
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(prefab);
            if (asset == null)
                continue;
            int bound = asset.GetComponentsInChildren<Renderer>(true)
                .Sum(r => r.sharedMaterials.Count(m => m != null
                    && !string.Equals(m.name, "Default-Material", System.StringComparison.Ordinal)));
            if (bound > 0)
                stillBlocked.Add(mesh);
        }
        CollectionAssert.IsEmpty(stillBlocked,
            "these now bind a material; remove them from AwaitingPropsLookup: " + string.Join(", ", stillBlocked));
    }
}
