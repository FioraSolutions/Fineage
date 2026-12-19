#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Batch: close UE→Unity loop seams on committed player locomotion clips (native m_RotationCurves).
/// CI guard + EditMode tests enforce the contract; run via menu or -executeMethod after importer changes.
/// </summary>
public static class L2AnimClipLoopSeamBatch
{
    const string MfighterClipFolder = "Assets/Resources/Data/Animations/Fighter/MFighter/Clips";

    [MenuItem("Fineage/Animations/Close loop seams (MFighter locomotion)")]
    public static void MenuRunMfighter() => Debug.Log(RunFolder(MfighterClipFolder));

    public static void RunCli()
    {
        bool ok = true;
        string result;
        try
        {
            result = RunFolder(MfighterClipFolder);
        }
        catch (Exception e)
        {
            result = e.ToString();
            ok = false;
        }

        Debug.Log("[AnimLoopSeam] " + result);
        EditorApplication.Exit(ok ? 0 : 1);
    }

    public static string RunFolder(string folder)
    {
        string[] guids = AssetDatabase.FindAssets("t:AnimationClip", new[] { folder });
        int touched = 0;
        int need = 0;
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null || !L2AnimClipPipeline.ShouldLoopCreatureLocomotion(clip.name))
                continue;
            if (L2AnimClipPipeline.NeedsLoopSeamClose(clip))
                need++;
            L2AnimClipPipeline.PostProcessPlayerExportClip(clip);
            EditorUtility.SetDirty(clip);
            touched++;
        }

        AssetDatabase.SaveAssets();
        return "folder=" + folder + " loopClips=" + touched + " neededSeam=" + need;
    }
}
#endif