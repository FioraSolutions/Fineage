#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Generates <c>Lobby_Basic.controller</c> with only player wait locomotion states (no combat clips).
/// CLI: Unity -batchmode -nographics -quit -projectPath l2-unity -executeMethod L2LobbyBasicControllerBuilder.RunCli
/// </summary>
public static class L2LobbyBasicControllerBuilder
{
    const string SourceControllerPath = "Assets/Resources/Data/Animations/Animator/_Template/Player_Basic.controller";
    const string TargetControllerPath = "Assets/Resources/Data/Animations/Animator/_Template/Lobby_Basic.controller";
    const string PlaceholderClipPath = "Assets/Resources/Data/Animations/Animator/_Template/Player_Basic.ao_social01_placeholder.anim";

    static readonly string[] WaitStateNames =
    {
        "wait_hand", "wait_1HS", "wait_2HS", "wait_bow", "wait_dual", "wait_pole", "wait_fist",
    };

    public static void RunCli()
    {
        string report;
        int code = 0;
        try
        {
            report = Run();
        }
        catch (Exception error)
        {
            report = error.ToString();
            code = 1;
        }

        Debug.Log("[LobbyBasic] " + report);
        File.WriteAllText("/tmp/fineage-lobby-basic-controller.txt", report);
        EditorApplication.Exit(code);
    }

    [MenuItem("Fineage/Animations/Build Lobby_Basic controller")]
    public static void Menu() => Debug.Log("[LobbyBasic] " + Run());

    public static string Run()
    {
        var source = AssetDatabase.LoadAssetAtPath<AnimatorController>(SourceControllerPath);
        if (source == null)
            throw new InvalidOperationException("missing " + SourceControllerPath);
        AnimationClip placeholder = AssetDatabase.LoadAssetAtPath<AnimationClip>(PlaceholderClipPath);
        if (placeholder == null)
            throw new InvalidOperationException("missing " + PlaceholderClipPath);

        AnimatorController target = AssetDatabase.LoadAssetAtPath<AnimatorController>(TargetControllerPath);
        if (target == null)
        {
            if (!AssetDatabase.CopyAsset(SourceControllerPath, TargetControllerPath))
                throw new InvalidOperationException("could not create " + TargetControllerPath);
            target = AssetDatabase.LoadAssetAtPath<AnimatorController>(TargetControllerPath);
        }

        if (target == null)
            throw new InvalidOperationException("missing " + TargetControllerPath);

        target.name = "Lobby_Basic";
        var kept = new HashSet<string>(WaitStateNames, StringComparer.Ordinal);
        ChildAnimatorState[] states = target.layers[0].stateMachine.states;
        for (int i = states.Length - 1; i >= 0; i--)
        {
            string name = states[i].state.name;
            if (kept.Contains(name))
            {
                states[i].state.motion = placeholder;
                continue;
            }

            target.layers[0].stateMachine.RemoveState(states[i].state);
        }

        EditorUtility.SetDirty(target);
        AssetDatabase.SaveAssets();
        return "Lobby_Basic retains wait states: " + string.Join(", ", WaitStateNames);
    }
}
#endif