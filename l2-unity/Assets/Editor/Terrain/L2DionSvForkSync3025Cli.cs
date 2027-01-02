#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Copies canonical dion_sv_t committed materials onto Dion_SV_S URP Lit forks.
/// Unity -batchmode -projectPath l2-unity -executeMethod L2DionSvForkSync3025Cli.RunCli
/// </summary>
public static class L2DionSvForkSync3025Cli
{
    const string Package = "dion_sv_t";
    const string MeshPkgFolder = "Dion_SV_S";

    public static void RunCli()
    {
        L2StaticMeshMaterialRole.ReloadForEditor();
        string meshRoot = Path.Combine("Assets", "Resources", "Data", "StaticMeshes", MeshPkgFolder, "Materials");
        int synced = 0;
        int missing = 0;
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { meshRoot }))
            {
                string forkPath = AssetDatabase.GUIDToAssetPath(guid);
                string name = Path.GetFileNameWithoutExtension(forkPath);
                Material fork = AssetDatabase.LoadAssetAtPath<Material>(forkPath);
                if (fork == null || !L2StaticMeshCommittedMatBinding.ShouldReplaceSlotMaterial(fork))
                    continue;
                if (!L2StaticMeshMaterialRole.TryGetCommittedMatAssetPath(Package, name, out string committedPath))
                {
                    missing++;
                    Debug.LogError("[DionSvForkSync] missing committed mat row for " + Package + "." + name);
                    continue;
                }

                Material canonical = AssetDatabase.LoadAssetAtPath<Material>(committedPath);
                if (canonical == null)
                {
                    missing++;
                    Debug.LogError("[DionSvForkSync] committed material missing at " + committedPath);
                    continue;
                }

                string keepName = fork.name;
                EditorUtility.CopySerialized(canonical, fork);
                fork.name = keepName;
                EditorUtility.SetDirty(fork);
                synced++;
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
            AssetDatabase.SaveAssets();
        }

        Debug.Log("[DionSvForkSync] synced " + synced + " fork(s), missing " + missing);
        EditorApplication.Exit(missing > 0 ? 1 : 0);
    }
}
#endif