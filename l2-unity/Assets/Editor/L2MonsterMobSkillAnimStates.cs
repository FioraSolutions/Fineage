#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Adds every MobSkillAnimgrp animator state to Monster_Basic (placeholder motion per state).
/// Run once after adding states; per-mesh clips bind via <see cref="NpcAnimationClipBinder"/> / prefab builder.
/// </summary>
public static class L2MonsterMobSkillAnimStates
{
    const string Root = "Assets/Resources/Data/Animations/";
    const string BaseControllerPath = Root + "Animator/_Template/Monster_Basic.controller";
    const string SpAtk01ClipPath = Root + "Animator/_Template/Monster_Basic.controller";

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

        Debug.Log("[MonsterMobSkillStates] " + report);
        File.WriteAllText("/tmp/fineage-monster-mobskill-states.txt", report);
        EditorApplication.Exit(code);
    }

    [MenuItem("Fineage/Animations/Wire Monster_Basic mob skill states")]
    public static void Menu() => Debug.Log("[MonsterMobSkillStates] " + Run());

    public static string Run()
    {
        var log = new List<string>();
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(BaseControllerPath);
        if (controller == null)
            throw new Exception("missing " + BaseControllerPath);

        AnimatorState spatk01 = FindState(controller, "spatk01");
        if (spatk01?.motion is not AnimationClip spatkTemplate)
            throw new Exception("spatk01 template clip missing on Monster_Basic");

        AnimationClip socialTemplate = AssetDatabase.LoadAssetAtPath<AnimationClip>(
            Root + "Animator/_Template/Monster_Basic.ao_social01_placeholder.anim");

        string[] wantStates = CollectDesiredStates();
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        float x = 720f;
        float y = 40f;
        for (int i = 0; i < wantStates.Length; i++)
        {
            string stateName = wantStates[i];
            if (FindState(controller, stateName) != null)
            {
                log.Add("exists " + stateName);
                continue;
            }

            AnimationClip motion = PickPlaceholder(stateName, spatkTemplate, socialTemplate);
            AnimatorState state = machine.AddState(stateName, new Vector3(x, y, 0f));
            y += 55f;
            state.motion = motion;
            state.speedParameterActive = UsesMatkSpd(stateName);
            state.speedParameter = UsesMatkSpd(stateName) ? "matkspd" : UsesPatkSpd(stateName) ? "patkspd" : "speed";
            EditorUtility.SetDirty(state);
            log.Add("added " + stateName);
        }

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        return string.Join(" | ", log);
    }

    static string[] CollectDesiredStates()
    {
        var set = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < MobSkillAnimgrpSequenceCatalog.SkillOverrideSlots.Length; i++)
            set.Add(MobSkillAnimgrpSequenceCatalog.SkillOverrideSlots[i]);
        set.Add("spwait");
        return set.ToArray();
    }

    static bool UsesMatkSpd(string stateName) =>
        stateName.StartsWith("spatk", StringComparison.OrdinalIgnoreCase)
        || stateName.StartsWith("magic", StringComparison.OrdinalIgnoreCase)
        || stateName == "spwait";

    static bool UsesPatkSpd(string stateName) =>
        stateName.StartsWith("atk", StringComparison.OrdinalIgnoreCase);

    static AnimationClip PickPlaceholder(string stateName, AnimationClip spatkTemplate, AnimationClip socialTemplate)
    {
        if (stateName.StartsWith("social", StringComparison.OrdinalIgnoreCase) && socialTemplate != null)
            return socialTemplate;
        return spatkTemplate;
    }

    static AnimatorState FindState(AnimatorController controller, string stateName)
    {
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        return machine.states.Select(s => s.state).FirstOrDefault(s => s != null && s.name == stateName);
    }
}
#endif