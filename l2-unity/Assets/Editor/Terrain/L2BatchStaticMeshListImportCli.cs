#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Import static mesh FBX and texture dependencies for a subset list (mini .t3d).
/// Env: <see cref="L2InterludeClientSettings.EnvUModelExportRoot"/>,
/// <c>FINEAGE_STATICMESH_LIST_T3D</c> (absolute path).
/// Unity -batchmode -nographics -quit -executeMethod L2BatchStaticMeshListImportCli.RunCli
/// </summary>
public static class L2BatchStaticMeshListImportCli
{
    public static void RunCli()
    {
        string exportRoot = Environment.GetEnvironmentVariable(L2InterludeClientSettings.EnvUModelExportRoot);
        if (!string.IsNullOrEmpty(exportRoot))
        {
            L2InterludeClientSettings.UModelExportRoot = exportRoot;
        }

        string listPath = Environment.GetEnvironmentVariable("FINEAGE_STATICMESH_LIST_T3D");
        if (string.IsNullOrEmpty(listPath) || !File.Exists(listPath))
        {
            Debug.LogError("[BatchStaticMeshImport] set FINEAGE_STATICMESH_LIST_T3D to an existing mini .t3d list");
            EditorApplication.Exit(1);
            return;
        }

        if (!L2InterludeClientSettings.TryValidateUModelExportRoot(out string exportMsg))
        {
            Debug.LogError("[BatchStaticMeshImport] " + exportMsg);
            EditorApplication.Exit(1);
            return;
        }

        L2T3DStaticMeshImporter.ImportFromT3d(listPath, false);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[BatchStaticMeshImport] imported static mesh assets from " + listPath);
        EditorApplication.Exit(0);
    }
}
#endif