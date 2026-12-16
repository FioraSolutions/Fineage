#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Unity -batchmode -quit -projectPath l2-unity -executeMethod L2EffectGlobalEffectPrefabRootBindCli.RunCli
/// Binds GlobalEffect prefab fields to composite prefab asset roots (one-shot / repair).
/// </summary>
public static class L2EffectGlobalEffectPrefabRootBindCli
{
    public static void RunCli()
    {
        try
        {
            int bound = L2EffectGeneratorSkillBinder.BindAllGlobalEffectPrefabRoots(out string summary);
            AssetDatabase.SaveAssets();
            Debug.Log("[L2EffectGenerator] GlobalEffect prefab-root bind ok " + summary + " count=" + bound);
            EditorApplication.Exit(0);
        }
        catch (Exception exception)
        {
            Debug.LogError("[L2EffectGenerator] GlobalEffect prefab-root bind failed: " + exception.Message);
            EditorApplication.Exit(1);
        }
    }
}
#endif