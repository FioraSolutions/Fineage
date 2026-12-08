using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Issue #2065: a social / posture clip must not animate localScale and must keep bone lengths in the
/// race rig's units. The MFighter Social_* import (07066c6971) baked the FBX cm conversion into a
/// constant localScale=100 on the skeleton root <c>.ao</c> and wrote positions 190x too small, so the
/// observer's pawn ballooned to giant size when the clip played.
/// Resolves clips exactly like the runtime (<see cref="InterludeSocialAnimationCatalog.TryLoadClip"/>).
/// </summary>
public sealed class SocialPostureClipRigContractEditModeTests
{
    static readonly string[] PostureStems = { "Sit", "SitWait", "Stand" };

    static string ClipAssetPath(AnimationClip clip) => AssetDatabase.GetAssetPath(clip);

    /// <summary>Committed locomotion clip of the race folder (same pick as the social importer's rig reference).</summary>
    static AnimationClip RigReference(CharacterRaceAnimation race)
    {
        string folder = "Assets/Resources/" + InterludeSocialAnimationCatalog.ClipResourcesFolder(race);
        AnimationClip fallback = null;
        foreach (string g in AssetDatabase.FindAssets("t:AnimationClip", new[] { folder }))
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            string n = System.IO.Path.GetFileNameWithoutExtension(p);
            if (n.IndexOf("_Social_", System.StringComparison.OrdinalIgnoreCase) >= 0)
                continue;
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(p);
            if (clip == null)
                continue;
            if (n.IndexOf("_wait_", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return clip;
            if (fallback == null)
                fallback = clip;
        }
        return fallback;
    }

    static string SkeletonRoot(AnimationClip clip)
    {
        foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(clip))
        {
            if (string.IsNullOrEmpty(b.path))
                continue;
            string first = b.path.Split('/')[0];
            if (L2AnimClipPipeline.IsSkeletonRootPath(first))
                return first;
        }
        return null;
    }

    [Test]
    public void Every_social_and_posture_clip_of_every_race_is_on_the_rig_contract()
    {
        var failures = new List<string>();
        int checkedClips = 0;

        foreach (var raceRow in InterludeSocialAnimationCatalog.AllRaces())
        {
            AnimationClip reference = RigReference(raceRow.Race);
            if (reference == null)
            {
                failures.Add("race=" + raceRow.Race + ": no committed locomotion clip to use as rig reference in " +
                             InterludeSocialAnimationCatalog.ClipResourcesFolder(raceRow.Race));
                continue;
            }
            string root = SkeletonRoot(reference);
            if (root == null)
            {
                failures.Add("race=" + raceRow.Race + ": rig reference " + reference.name + " has no '.ao' skeleton root path");
                continue;
            }

            var entries = new List<(string Label, string Stem)>();
            foreach (int wire in InterludeSocialAnimationCatalog.AllMappedSocialActionIds())
            {
                InterludeSocialAnimationCatalog.TryGetClipStem(wire, out string stem);
                entries.Add(("wire=" + wire, stem));
            }
            foreach (string p in PostureStems)
                entries.Add(("posture", p));

            foreach (var e in entries)
            {
                if (!InterludeSocialAnimationCatalog.TryLoadClip(raceRow.Race, e.Stem, out AnimationClip clip) || clip == null)
                {
                    failures.Add("race=" + raceRow.Race + " " + e.Label + " stem=" + e.Stem + ": clip not found");
                    continue;
                }
                checkedClips++;
                List<string> problems = L2AnimClipPipeline.RigContractProblems(clip, reference, root);
                if (problems.Count > 0)
                {
                    failures.Add("race=" + raceRow.Race + " (" + InterludeSocialAnimationCatalog.GenderLabel(raceRow.Race) + ") " +
                                 e.Label + " clip=" + ClipAssetPath(clip) + ": " + string.Join("; ", problems));
                }
            }
        }

        Assert.Greater(checkedClips, 0, "no social/posture clips resolved");
        if (failures.Count > 0)
        {
            var sb = new StringBuilder();
            sb.Append(failures.Count).Append(" social/posture clip(s) off the rig contract (giant / collapsed pawn):\n");
            foreach (string f in failures)
                sb.Append("  ").Append(f).Append('\n');
            Assert.Fail(sb.ToString());
        }
    }
}
