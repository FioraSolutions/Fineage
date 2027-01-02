#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Unity -batchmode -projectPath l2-unity -executeMethod L2InterludeMaterialBinderCli.RunCli
/// Env: L2_UMODEL_EXPORT_DIR (optional umodel export roots, semicolon-separated),
/// FINEAGE_MAT_BIND_TILE_SCOPE (optional tile id for scoped bind).
/// </summary>
public static class L2InterludeMaterialBinderCli
{
    public static void RunCli()
    {
        var log = new List<string>();
        IEnumerable<string> roots = null;
        string exportEnv = Environment.GetEnvironmentVariable("L2_UMODEL_EXPORT_DIR");
        if (!string.IsNullOrWhiteSpace(exportEnv))
        {
            var list = new List<string>();
            foreach (string part in exportEnv.Split(new[] { ';', Path.PathSeparator }, StringSplitOptions.RemoveEmptyEntries))
            {
                string trimmed = part.Trim();
                if (Directory.Exists(trimmed))
                    list.Add(trimmed);
            }
            if (list.Count > 0)
                roots = list;
        }

        string tile = Environment.GetEnvironmentVariable("FINEAGE_MAT_BIND_TILE_SCOPE");
        try
        {
            L2InterludeMaterialBinder.Bind(roots, log, string.IsNullOrWhiteSpace(tile) ? null : tile.Trim());
        }
        catch (Exception ex)
        {
            Debug.LogError("[MatBinderCli] " + ex);
            EditorApplication.Exit(1);
            return;
        }

        foreach (string line in log)
            Debug.Log("[MatBinderCli] " + line);
        EditorApplication.Exit(0);
    }
}
#endif