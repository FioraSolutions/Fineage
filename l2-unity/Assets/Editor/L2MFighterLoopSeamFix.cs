using System.IO;
using UnityEditor;

/// <summary>
/// MFighter idle/walk/run/atkWait loops jerk at the wrap: UE interpolates last->first, Unity stops at the last key.
/// Idempotent; delegates to <see cref="L2AnimClipPipeline.CloseLoopSeam"/> (native rotation curves + float curves).
/// </summary>
[InitializeOnLoad]
public static class L2MFighterLoopSeamFix
{
    const string DoneKey = "Fineage.MFighterLoopSeamFix.v2";

    static L2MFighterLoopSeamFix()
    {
        if (EditorPrefs.GetBool(DoneKey, false)) return;
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            L2AnimClipLoopSeamBatch.RunFolder(
                "Assets/Resources/Data/Animations/Fighter/MFighter/Clips");
            EditorPrefs.SetBool(DoneKey, true);
        };
    }

    [MenuItem("Fineage/Animations/Fix MFighter loop seams")]
    public static void Run()
    {
        UnityEngine.Debug.Log(L2AnimClipLoopSeamBatch.RunFolder(
            "Assets/Resources/Data/Animations/Fighter/MFighter/Clips"));
    }
}