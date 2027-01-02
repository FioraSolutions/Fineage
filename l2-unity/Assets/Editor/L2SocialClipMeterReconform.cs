#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Re-runs <see cref="L2AnimClipPipeline.ConformToRigContract"/> on committed Social_* /
/// posture clips that already exist. Import paths skip existing files; use this after fixing
/// the shared meter pipeline or when a race folder still has centimetre positions (Refs #3527).
/// </summary>
public static class L2SocialClipMeterReconform
{
    const string Root = "Assets/Resources/Data/Animations/";

    static readonly string[] PostureStems = { "Sit", "SitWait", "Stand" };

    public static void RunCli()
    {
        string[] args = BatchArgs.After("L2SocialClipMeterReconform.RunCli");
        string onlyRace = args.Length > 0 ? args[0] : null;
        string report;
        bool ok = true;
        try
        {
            report = Run(onlyRace);
        }
        catch (Exception e)
        {
            report = e.ToString();
            ok = false;
        }

        Debug.Log("[SocialMeterReconform] " + report);
        File.WriteAllText("/tmp/fineage-social-meter-reconform.txt", report);
        EditorApplication.Exit(ok ? 0 : 1);
    }

    [MenuItem("Fineage/Animations/Reconform social + posture clip meter contract")]
    public static void Menu() => Debug.Log("[SocialMeterReconform] " + Run(null));

    public static string Run(string onlyRace)
    {
        var log = new List<string>();
        int fixedClips = 0;
        int stillBad = 0;

        foreach ((CharacterRaceAnimation raceAnim, string _, string clipRaceSuffix) in InterludeSocialAnimationCatalog.AllRaces())
        {
            if (!string.IsNullOrEmpty(onlyRace)
                && !string.Equals(clipRaceSuffix, onlyRace, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(raceAnim.ToString(), onlyRace, StringComparison.OrdinalIgnoreCase))
                continue;

            string folder = Root + InterludeSocialAnimationCatalog.ClipResourcesFolder(raceAnim);
            if (!AssetDatabase.IsValidFolder(folder.TrimEnd('/')))
            {
                log.Add(raceAnim + ": missing folder " + folder);
                continue;
            }

            AnimationClip reference = L2AnimClipPipeline.CommittedRigReference(folder);
            if (reference == null)
            {
                log.Add(raceAnim + ": no rig reference in " + folder);
                continue;
            }

            string root = L2AnimClipPipeline.SkeletonRootPath(reference);
            var targets = new List<(string stem, string path)>();
            foreach (int wire in InterludeSocialAnimationCatalog.AllMappedSocialActionIds())
            {
                InterludeSocialAnimationCatalog.TryGetClipStem(wire, out string stem);
                if (TryFindClipAsset(folder, raceAnim, stem, out string path))
                    targets.Add((stem, path));
            }

            foreach (string stem in PostureStems)
            {
                if (TryFindClipAsset(folder, raceAnim, stem, out string path))
                    targets.Add((stem, path));
            }

            foreach (var (stem, path) in targets)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (clip == null)
                    continue;

                List<string> before = L2AnimClipPipeline.RigContractProblems(clip, reference, root);
                if (before.Count == 0)
                    continue;

                var working = UnityEngine.Object.Instantiate(clip);
                float factor = L2AnimClipPipeline.NormalizeToReferenceRig(working, reference, root);
                L2AnimClipPipeline.PostProcessPlayerExportClip(working);
                List<string> after = L2AnimClipPipeline.RigContractProblems(working, reference, root);
                if (after.Count > 0)
                {
                    stillBad++;
                    log.Add(raceAnim + " " + stem + " still bad after factor=" + factor + ": "
                            + string.Join("; ", after));
                    UnityEngine.Object.DestroyImmediate(working);
                    continue;
                }

                EditorUtility.CopySerialized(working, clip);
                clip.name = Path.GetFileNameWithoutExtension(path);
                EditorUtility.SetDirty(clip);
                fixedClips++;
                log.Add(raceAnim + " " + stem + " reconformed factor=" + factor.ToString("0.####") + " " + path);
                UnityEngine.Object.DestroyImmediate(working);
            }
        }

        AssetDatabase.SaveAssets();
        log.Insert(0, "fixed=" + fixedClips + " stillBad=" + stillBad);
        return string.Join("\n", log);
    }

    static bool TryFindClipAsset(string folder, CharacterRaceAnimation race, string stem, out string path)
    {
        path = null;
        if (!InterludeSocialAnimationCatalog.TryLoadClip(race, stem, out AnimationClip clip) || clip == null)
            return false;
        path = AssetDatabase.GetAssetPath(clip);
        return !string.IsNullOrEmpty(path) && path.StartsWith(folder, StringComparison.Ordinal);
    }
}
#endif