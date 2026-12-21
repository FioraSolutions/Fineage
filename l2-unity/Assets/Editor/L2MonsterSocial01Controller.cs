#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Wires <c>social01</c> into Monster_Basic (retail random-idle social slot). Per-monster clips bind via
/// <see cref="L2MonsterPrefabBuilder"/> override slots.
///
///   Unity -batchmode -nographics -quit -projectPath l2-unity \
///     -executeMethod L2MonsterSocial01Controller.RunCli
/// </summary>
public static class L2MonsterSocial01Controller
{
    const string Root = "Assets/Resources/Data/Animations/";
    const string BaseControllerPath = Root + "Animator/_Template/Monster_Basic.controller";
    const string PlaceholderClipPath = Root + "Animator/_Template/Monster_Basic.ao_social01_placeholder.anim";
    const string StateName = InterludeSocialAnimationCatalog.SocialAnimatorStateName;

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
        Debug.Log("[MonsterSocial01Ctl] " + report);
        File.WriteAllText("/tmp/fineage-monster-social01-controller.txt", report);
        EditorApplication.Exit(code);
    }

    [MenuItem("Fineage/Animations/Wire monster social01 gesture")]
    public static void Menu() => Debug.Log("[MonsterSocial01Ctl] " + Run());

    public static string Run()
    {
        var log = new List<string>();
        AnimationClip baseClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(PlaceholderClipPath);
        if (baseClip == null)
            throw new Exception("missing placeholder " + PlaceholderClipPath);

        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(BaseControllerPath);
        if (controller == null)
            throw new Exception("missing " + BaseControllerPath);

        AnimatorState state = EnsureState(controller, baseClip, log);
        EnsureSocialBehaviour(state, log);
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        return string.Join(" | ", log);
    }

    static AnimatorState EnsureState(AnimatorController controller, AnimationClip motion, List<string> log)
    {
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState state = machine.states
            .Select(s => s.state)
            .FirstOrDefault(s => s != null && s.name == StateName);

        if (state == null)
        {
            state = machine.AddState(StateName, new Vector3(650f, 230f, 0f));
            log.Add("state added " + StateName);
        }
        else
        {
            log.Add("state exists " + StateName);
        }

        state.motion = motion;
        state.speedParameterActive = false;
        EditorUtility.SetDirty(state);
        return state;
    }

    static void EnsureSocialBehaviour(AnimatorState state, List<string> log)
    {
        MonsterStateSocial behaviour = state.behaviours.OfType<MonsterStateSocial>().FirstOrDefault();
        if (behaviour == null)
        {
            behaviour = state.AddStateMachineBehaviour<MonsterStateSocial>();
            log.Add("behaviour added");
        }
        else
        {
            log.Add("behaviour exists");
        }
        EditorUtility.SetDirty(behaviour);
        EditorUtility.SetDirty(state);
    }
}
#endif