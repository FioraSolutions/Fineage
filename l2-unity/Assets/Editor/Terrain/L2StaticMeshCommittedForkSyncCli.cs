#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Copies canonical committed world materials onto matching URP Lit forks under
/// <c>StaticMeshes/*/Materials</c>. Env: <c>L2_FORK_SYNC_PACKAGE</c>, optional <c>L2_FORK_SYNC_MESH_FOLDER</c>.
/// Unity -batchmode -projectPath l2-unity -executeMethod L2StaticMeshCommittedForkSyncCli.RunCli
/// </summary>
public static class L2StaticMeshCommittedForkSyncCli
{
    public static void RunCli() =>
        Run(
            Environment.GetEnvironmentVariable("L2_FORK_SYNC_PACKAGE"),
            Environment.GetEnvironmentVariable("L2_FORK_SYNC_MESH_FOLDER"));

    public static void RunDionNorthVillage2727Cli() => Run("dion_northvillage_t", "Dion_NorthVillage_S");

    public static void RunDionSv3025Cli() => Run("dion_sv_t", "Dion_SV_S");

    public static void Run(string texturePackage, string meshFolder)
    {
        if (string.IsNullOrWhiteSpace(texturePackage) || string.IsNullOrWhiteSpace(meshFolder))
        {
            Debug.LogError(
                "[StaticMeshForkSync] set L2_FORK_SYNC_PACKAGE and L2_FORK_SYNC_MESH_FOLDER "
                + "(or call a package-specific entry point).");
            EditorApplication.Exit(2);
            return;
        }

        L2StaticMeshMaterialRole.ReloadForEditor();
        string meshRoot = Path.Combine("Assets", "Resources", "Data", "StaticMeshes", meshFolder, "Materials");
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
                if (!L2StaticMeshMaterialRole.TryGetCommittedMatAssetPath(texturePackage, name, out string committedPath))
                {
                    missing++;
                    Debug.LogError("[StaticMeshForkSync] missing committed mat row for " + texturePackage + "." + name);
                    continue;
                }

                Material canonical = AssetDatabase.LoadAssetAtPath<Material>(committedPath);
                if (canonical == null)
                {
                    missing++;
                    Debug.LogError("[StaticMeshForkSync] committed material missing at " + committedPath);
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

        Debug.Log("[StaticMeshForkSync] " + texturePackage + "/" + meshFolder + ": synced " + synced + " fork(s), missing " + missing);
        EditorApplication.Exit(missing > 0 ? 1 : 0);
    }
}
#endif