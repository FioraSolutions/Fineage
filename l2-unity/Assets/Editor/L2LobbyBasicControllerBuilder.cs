#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Regenerates <c>Lobby_Basic.controller</c> and named wait placeholder clips (repo script also writes YAML).
/// CLI: Unity -batchmode -nographics -quit -projectPath l2-unity -executeMethod L2LobbyBasicControllerBuilder.RunCli
/// </summary>
public static class L2LobbyBasicControllerBuilder
{
    const string TargetControllerPath = "Assets/Resources/Data/Animations/Animator/_Template/Lobby_Basic.controller";
    const string PlaceholderDir = "Assets/Resources/Data/Animations/Animator/_Template/Lobby/WaitPlaceholders/";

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
        var clips = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < WaitStateNames.Length; i++)
        {
            string state = WaitStateNames[i];
            string path = PlaceholderDir + "Lobby_Basic." + state + ".anim";
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
                throw new InvalidOperationException("missing placeholder clip " + path);
            if (!string.Equals(clip.name, state, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(
                    "placeholder clip name mismatch path=" + path + " clip.name=" + clip.name + " expected=" + state);
            clips[state] = clip;
        }

        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(TargetControllerPath);
        if (controller == null)
            throw new InvalidOperationException("missing " + TargetControllerPath);

        ChildAnimatorState[] states = controller.layers[0].stateMachine.states;
        var keep = new HashSet<string>(WaitStateNames, StringComparer.Ordinal);
        for (int i = states.Length - 1; i >= 0; i--)
        {
            string name = states[i].state.name;
            if (!keep.Contains(name))
            {
                controller.layers[0].stateMachine.RemoveState(states[i].state);
                continue;
            }

            if (!clips.TryGetValue(name, out AnimationClip clip))
                throw new InvalidOperationException("Lobby_Basic state missing placeholder clip " + name);
            states[i].state.motion = clip;
        }

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        return "Lobby_Basic wired to named wait placeholders: " + string.Join(", ", WaitStateNames);
    }
}
#endif