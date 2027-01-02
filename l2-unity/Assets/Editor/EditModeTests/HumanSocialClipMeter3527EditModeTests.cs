using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Refs #3527 — Human (MFighter / FFighter) social gestures must stay on the race rig meter
/// contract. Social clips play through the Animator override slot without
/// <see cref="MotionBoneScale"/>, so centimetre positions on a unit-scale skeleton inflate the pawn.
/// Dark Elf was the control race in the playtest; MDarkElf clips are the parity reference.
/// </summary>
public sealed class HumanSocialClipMeter3527EditModeTests
{
    static readonly CharacterRaceAnimation[] HumanRaces =
    {
        CharacterRaceAnimation.MFighter,
        CharacterRaceAnimation.FFighter,
    };

    [Test]
    public void Human_social_clips_match_rig_reference_like_Dark_Elf()
    {
        var failures = new List<string>();
        foreach (CharacterRaceAnimation race in HumanRaces)
        {
            string folder = "Assets/Resources/" + InterludeSocialAnimationCatalog.ClipResourcesFolder(race);
            AnimationClip reference = L2AnimClipPipeline.CommittedRigReference(folder);
            Assert.IsNotNull(reference, "missing rig reference for " + race);
            string root = L2AnimClipPipeline.SkeletonRootPath(reference);
            Assert.IsNotNull(root, "rig reference has no skeleton root for " + race);

            foreach (int wire in InterludeSocialAnimationCatalog.AllMappedSocialActionIds())
            {
                InterludeSocialAnimationCatalog.TryGetClipStem(wire, out string stem);
                if (!InterludeSocialAnimationCatalog.TryLoadClip(race, stem, out AnimationClip clip) || clip == null)
                {
                    failures.Add(race + " wire=" + wire + " stem=" + stem + ": clip not found");
                    continue;
                }

                List<string> problems = L2AnimClipPipeline.RigContractProblems(clip, reference, root);
                if (problems.Count > 0)
                {
                    failures.Add(race + " wire=" + wire + " clip=" + AssetDatabase.GetAssetPath(clip) + ": "
                                 + string.Join("; ", problems));
                }
            }
        }

        if (failures.Count > 0)
        {
            var sb = new StringBuilder();
            sb.Append("Human social clips off meter contract (giant pawn during social01):\n");
            foreach (string line in failures)
                sb.Append("  ").Append(line).Append('\n');
            Assert.Fail(sb.ToString());
        }
    }
}