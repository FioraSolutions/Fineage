using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #3027 step 1: AnimTween.txt rows for UKX mesh names used by shipped creatures but missing from the table.
/// </summary>
public sealed class MobSkillAnimTween3027EditModeTests
{
    const string LilimKnightUkXMesh = "lilim_kinght_anim";
    const string PatriarchMesh = "a_patriarch_MElf_anim";

    static readonly (string mesh, string query, int frames)[] ExpectedRows =
    {
        (LilimKnightUkXMesh, "atk01", 55),
        (LilimKnightUkXMesh, "atkwait", 71),
        (LilimKnightUkXMesh, "death", 71),
        (LilimKnightUkXMesh, "deathwait", 1),
        (LilimKnightUkXMesh, "run", 29),
        (LilimKnightUkXMesh, "spatk01", 76),
        (LilimKnightUkXMesh, "spatk02", 76),
        (LilimKnightUkXMesh, "spwait01", 81),
        (LilimKnightUkXMesh, "wait", 81),
        (LilimKnightUkXMesh, "walk", 41),
        (PatriarchMesh, "atk01_hand", 46),
        (PatriarchMesh, "atk01_1hs", 46),
        (PatriarchMesh, "atkwait_hand", 24),
        (PatriarchMesh, "atkwait_1hs", 24),
        (PatriarchMesh, "wait_hand", 61),
        (PatriarchMesh, "wait_1hs", 61),
        (PatriarchMesh, "walk_1hs", 25),
        (PatriarchMesh, "run_1hs", 25),
        (PatriarchMesh, "magic_1hs", 61),
    };

    [OneTimeSetUp]
    public void LoadAnimTween() => EditModeAnimTween.Bind();

    [OneTimeTearDown]
    public void UnloadAnimTween() => EditModeAnimTween.Unbind();

    [Test]
    public void InterludeSkeletalMeshAnimation_maps_lilim_knight_m00_to_kinght_typo_mesh()
    {
        string path = Path.Combine(Application.streamingAssetsPath, "Data/Meta/InterludeSkeletalMeshAnimation.tsv");
        Assert.IsTrue(File.Exists(path), path);
        string text = File.ReadAllText(path);
        StringAssert.Contains("lilim_knight_m00\t" + LilimKnightUkXMesh, text.Replace("\r", ""));
    }

    [Test]
    public void AnimTween_resolves_all_nineteen_3027_missing_rows_with_retail_frame_counts()
    {
        AnimTweenTable table = AnimTweenTable.Instance;
        Assert.Greater(table.Count, 0, "AnimTween table must load from StreamingAssets");

        var errors = new List<string>(ExpectedRows.Length);
        for (int i = 0; i < ExpectedRows.Length; i++)
        {
            (string mesh, string query, int frames) = ExpectedRows[i];
            if (!table.TryResolveExactSequence(mesh, query, out string canonical))
            {
                errors.Add(mesh + "\t" + query + "\tmissing");
                continue;
            }

            float expectedSeconds = (frames - 1) / 30f;
            if (!table.TryGetSequenceSeconds(mesh, canonical, out float loaded) || Mathf.Abs(loaded - expectedSeconds) > 0.0001f)
                errors.Add(mesh + "\t" + query + "\tseconds=" + loaded + " expected=" + expectedSeconds);
        }

        Assert.IsEmpty(errors, string.Join("\n", errors));
    }

    [Test]
    public void AnimTween_does_not_alias_lilim_knight_and_lilim_kinght_mesh_keys()
    {
        AnimTweenTable table = AnimTweenTable.Instance;
        Assert.IsTrue(table.HasMeshAnimation("lilim_knight_anim"));
        Assert.IsTrue(table.HasMeshAnimation(LilimKnightUkXMesh));
        Assert.IsTrue(table.TryResolveExactSequence("lilim_knight_anim", "atk01", out _));
        Assert.IsTrue(table.TryResolveExactSequence(LilimKnightUkXMesh, "atk01", out string kinghtSeq));
        Assert.IsTrue(table.TryGetSequenceSeconds(LilimKnightUkXMesh, kinghtSeq, out float kinghtSeconds));
        Assert.AreEqual((55 - 1) / 30f, kinghtSeconds, 0.0001f);
    }
}