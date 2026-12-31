#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Batch-update only start-location shape fields on effect materials.
/// Unity -batchmode -projectPath l2-unity -executeMethod L2EffectMaterialShapeRebakeCli.RunCli
/// </summary>
public static class L2EffectMaterialShapeRebakeCli
{
    public static void RunCli()
    {
        L2EffectMaterialShapeRebake.Report report =
            L2EffectMaterialShapeRebake.RebakeAllCommittedEffectMaterials(saveAssets: true);
        LogReport(report);
        int exitCode = report.Errors.Count > 0 ? 1 : 0;
        EditorApplication.Exit(exitCode);
    }

    [MenuItem("L2/Effects/Rebake start-location shape fields (all effect mats)")]
    public static void RunFromMenu()
    {
        L2EffectMaterialShapeRebake.Report report =
            L2EffectMaterialShapeRebake.RebakeAllCommittedEffectMaterials(saveAssets: true);
        LogReport(report);
    }

    static void LogReport(L2EffectMaterialShapeRebake.Report report)
    {
        Debug.Log(
            "[L2EffectMaterialShapeRebake] scanned=" + report.MatFilesScanned +
            " updated=" + report.ShapeFieldsUpdated +
            " alreadyMatched=" + report.AlreadyMatched +
            " matsWithoutUc=" + report.MatsWithoutUc.Count +
            " matsNoEmitter=" + report.MatsWithUcButNoEmitter.Count +
            " errors=" + report.Errors.Count);
        if (report.MatsWithoutUc.Count > 0)
        {
            Debug.LogWarning(
                "[L2EffectMaterialShapeRebake] mats without matching .uc (first 20):\n" +
                string.Join("\n", report.MatsWithoutUc.Take(20)));
        }

        if (report.MatsWithUcButNoEmitter.Count > 0)
        {
            Debug.LogWarning(
                "[L2EffectMaterialShapeRebake] mats with UC but no emitter match (first 20):\n" +
                string.Join("\n", report.MatsWithUcButNoEmitter.Take(20)));
        }

        foreach (string err in report.Errors)
        {
            Debug.LogError("[L2EffectMaterialShapeRebake] " + err);
        }
    }
}
#endif