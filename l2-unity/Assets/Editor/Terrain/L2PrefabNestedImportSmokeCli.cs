#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Forces a reimport of prefabs that previously failed when nested sources were missing.
/// Used after CI guard <c>scripts/check-prefab-nested-references.py</c> and tile rebakes.
/// Unity -batchmode -nographics -quit -executeMethod L2PrefabNestedImportSmokeCli.RunCli
/// </summary>
public static class L2PrefabNestedImportSmokeCli
{
    static readonly string[] SmokePrefabPaths =
    {
        "Assets/Resources/Data/Maps/16_25/StaticMeshes.prefab",
    };

    public static void RunCli()
    {
        bool ok = true;
        foreach (string assetPath in SmokePrefabPaths)
        {
            string absolute = Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath));
            if (!File.Exists(absolute))
            {
                Debug.LogError("[PrefabImportSmoke] missing " + assetPath);
                ok = false;
                continue;
            }

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            UnityEngine.Object main = AssetDatabase.LoadMainAssetAtPath(assetPath);
            if (main == null)
            {
                Debug.LogError("[PrefabImportSmoke] import produced no main asset for " + assetPath);
                ok = false;
            }
            else
            {
                Debug.Log("[PrefabImportSmoke] ok " + assetPath);
            }
        }

        AssetDatabase.SaveAssets();
        EditorApplication.Exit(ok ? 0 : 1);
    }
}
#endif