using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Issue #2065 / Refs #3527: a social / posture clip must not animate localScale and must keep bone
/// lengths in the race rig's units. The MFighter Social_* import (07066c6971) baked the FBX cm
/// conversion into a constant localScale=100 on the skeleton root <c>.ao</c> without rescaling
/// positions to metres; after skeleton-root scale was reset to 1 the clips still carried ~100× too
/// large localPosition curves, so the pawn ballooned during <c>social01</c> (Dark Elf was already on
/// contract). Social playback does not pass through <see cref="MotionBoneScale"/>.
/// Resolves clips exactly like the runtime (<see cref="InterludeSocialAnimationCatalog.TryLoadClip"/>).
/// </summary>
public sealed class SocialPostureClipRigContractEditModeTests
{
    static readonly string[] PostureStems = { "Sit", "SitWait", "Stand" };

    static string ClipAssetPath(AnimationClip clip) => AssetDatabase.GetAssetPath(clip);

    /// <summary>Committed locomotion clip of the race folder, via the one shared pick every clip importer uses.</summary>
    static AnimationClip RigReference(CharacterRaceAnimation race)
    {
        return L2AnimClipPipeline.CommittedRigReference("Assets/Resources/" + InterludeSocialAnimationCatalog.ClipResourcesFolder(race));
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
            string root = L2AnimClipPipeline.SkeletonRootPath(reference);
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
