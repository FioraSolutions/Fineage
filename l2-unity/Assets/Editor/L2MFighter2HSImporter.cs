#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Re-exports MFighter 2HS idle/locomotion clips (<c>wait_2HS_MFighter</c>,
/// <c>walk_2HS_MFighter</c>, <c>run_2HS_MFighter</c>) from the original Interlude
/// <c>Fighter.ukx</c> (<c>MFighter_anim.psa</c> + <c>MFighter_m000_b.psk</c> ->
/// Blender <c>psk_psa_to_fbx.py</c> staged at <c>Assets/L2ImportTmp/MFighter_anim.fbx</c>).
///
/// Issue #2632: the previously committed MFighter 2HS idle/walk/run clips came from a
/// later chronicle (one-handed shoulder carry) instead of Interlude's two-handed low grip.
///
///   Unity -batchmode -nographics -quit -projectPath l2-unity \
///     -executeMethod L2MFighter2HSImporter.RunCli
/// </summary>
public static class L2MFighter2HSImporter
{
    const string Src = "Assets/L2ImportTmp/MFighter_anim.fbx";
    const string Root = "Assets/Resources/Data/Animations/";
    const string ClipDir = Root + "Fighter/MFighter/Clips/";
    const string RefClip = ClipDir + "MFighter_m000_b.ao_SpAtk01_1HS_MFighter.anim";
    const string AnimFbx = Root + "Fighter/MFighter/Models/anim/MFighter_anim.fbx";
    const string RootBone = "MFighter_m000_b.ao";

    static readonly (string SourceTake, string DestFile)[] Targets =
    {
        ("Wait_2HS_MFighter", "MFighter_m000_b.ao_wait_2HS_MFighter.anim"),
        ("Walk_2HS_MFighter", "MFighter_m000_b.ao_walk_2HS_MFighter.anim"),
        ("Run_2HS_MFighter", "MFighter_m000_b.ao_run_2HS_MFighter.anim"),
    };

    public static void RunCli()
    {
        string report;
        int code = 0;
        try
        {
            report = Build();
        }
        catch (Exception error)
        {
            report = error.ToString();
            code = 1;
        }
        Debug.Log("[MFighter2HS] " + report);
        File.WriteAllText("/tmp/fineage-2632-import.txt", report);
        EditorApplication.Exit(code);
    }

    static void EnsureImporter()
    {
        var refImp = (ModelImporter)AssetImporter.GetAtPath(AnimFbx);
        var imp = (ModelImporter)AssetImporter.GetAtPath(Src);
        if (imp == null)
            throw new Exception("missing " + Src + " (stage the Interlude PSA->FBX conversion there first)");

        if (refImp != null)
        {
            imp.globalScale = refImp.globalScale;
            imp.useFileScale = refImp.useFileScale;
            imp.useFileUnits = refImp.useFileUnits;
            imp.bakeAxisConversion = refImp.bakeAxisConversion;
            imp.animationCompression = refImp.animationCompression;
        }
        imp.animationType = ModelImporterAnimationType.Generic;
        imp.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
        imp.importAnimation = true;
        imp.resampleCurves = true;

        ModelImporterClipAnimation[] takes = imp.defaultClipAnimations;
        if (takes != null && takes.Length > 0)
        {
            ModelImporterClipAnimation[] wanted = takes
                .Where(t => Targets.Any(x => MatchesTakeName(t.name, x.SourceTake)))
                .ToArray();
            if (wanted.Length > 0)
                imp.clipAnimations = wanted;
        }
        imp.SaveAndReimport();
    }

    static Dictionary<string, string> SkeletonPaths()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [RootBone.ToLowerInvariant()] = RootBone
        };
        string dir = ClipDir.TrimEnd('/');
        foreach (string guid in AssetDatabase.FindAssets("t:AnimationClip", new[] { dir }))
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(AssetDatabase.GUIDToAssetPath(guid));
            if (clip == null)
                continue;
            foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip))
            {
                string path = binding.path;
                if (string.IsNullOrEmpty(path))
                    continue;
                if (!path.Equals(RootBone, StringComparison.Ordinal) &&
                    !path.StartsWith(RootBone + "/", StringComparison.Ordinal))
                    continue;
                string leaf = path.Substring(path.LastIndexOf('/') + 1).ToLowerInvariant();
                map[leaf] = path;
            }
        }
        return map;
    }


    static bool MatchesTakeName(string clipName, string takeName)
    {
        if (string.IsNullOrEmpty(clipName) || string.IsNullOrEmpty(takeName))
            return false;
        return clipName.Equals(takeName, StringComparison.OrdinalIgnoreCase)
            || clipName.Equals("ao_" + takeName, StringComparison.OrdinalIgnoreCase)
            || clipName.EndsWith("|ao_" + takeName, StringComparison.OrdinalIgnoreCase)
            || clipName.EndsWith("|" + takeName, StringComparison.OrdinalIgnoreCase);
    }

    static AnimationClip FindSourceTake(string takeName)
    {
        foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(Src))
        {
            if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__", StringComparison.Ordinal) &&
                MatchesTakeName(clip.name, takeName))
                return clip;
        }
        return null;
    }

    static AnimationClip Remap(AnimationClip src, Dictionary<string, string> map, out int unmapped)
    {
        var dst = new AnimationClip { frameRate = src.frameRate };
        unmapped = 0;
        foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(src))
        {
            string leaf = binding.path.Length == 0
                ? RootBone
                : binding.path.Substring(binding.path.LastIndexOf('/') + 1);
            if (!map.TryGetValue(leaf, out string path))
            {
                unmapped++;
                continue;
            }
            var target = binding;
            target.path = path;
            AnimationUtility.SetEditorCurve(dst, target, AnimationUtility.GetEditorCurve(src, binding));
        }
        L2AnimClipPipeline.StripRedundantEulerCurves(dst);
        return dst;
    }

    static string Build()
    {
        EnsureImporter();
        var map = SkeletonPaths();
        AnimationClip rigReference = AssetDatabase.LoadAssetAtPath<AnimationClip>(RefClip);
        if (rigReference == null)
            throw new Exception("missing rig reference " + RefClip);

        var lines = new List<string>();
        foreach (var (sourceTake, destFile) in Targets)
        {
            AnimationClip src = FindSourceTake(sourceTake);
            if (src == null)
                throw new Exception("missing source take " + sourceTake + " in " + Src);

            int unmapped;
            AnimationClip dst = Remap(src, map, out unmapped);
            dst.name = Path.GetFileNameWithoutExtension(destFile);

            var conform = L2AnimClipPipeline.ConformToRigContract(dst, rigReference, "[MFighter2HSImport]", sourceTake);
            if (!conform.Ok)
                throw new Exception(sourceTake + " rejected by rig contract: " + string.Join("; ", conform.Problems));

            string destPath = ClipDir + destFile;
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(destPath);
            AnimationEvent[] preservedEvents = existing != null
                ? AnimationUtility.GetAnimationEvents(existing)
                : Array.Empty<AnimationEvent>();

            L2AnimClipPipeline.PostProcessPlayerExportClip(dst);
            AnimationUtility.SetAnimationEvents(dst, preservedEvents);

            if (existing != null)
            {
                EditorUtility.CopySerialized(dst, existing);
                existing.name = dst.name;
                EditorUtility.SetDirty(existing);
            }
            else
            {
                AssetDatabase.CreateAsset(dst, destPath);
            }

            lines.Add($"{destFile}: len={dst.length:F4}s fps={dst.frameRate} factor={conform.Factor:G6} unmapped={unmapped} events={preservedEvents.Length}");
        }

        AssetDatabase.SaveAssets();
        return string.Join("\n", lines);
    }
}
#endif
