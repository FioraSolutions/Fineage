#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Env: FINEAGE_CUBEMAP_PACKAGES=speaking2f_t,FX_E_T (folders under Data/Textures).
/// Unity -batchmode -nographics -quit -executeMethod L2Ue2CubemapImportCli.RunCli
/// </summary>
public static class L2Ue2CubemapImportCli
{
    const string TexRoot = "Assets/Resources/Data/Textures";

    public static void RunCli()
    {
        HashSet<string> want = ParsePackages(Environment.GetEnvironmentVariable("FINEAGE_CUBEMAP_PACKAGES"));
        if (want.Count == 0)
        {
            Debug.LogError("[CubemapImport] FINEAGE_CUBEMAP_PACKAGES is empty");
            EditorApplication.Exit(1);
            return;
        }

        int ok = 0;
        int fail = 0;
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (string pkg in want)
            {
                string abs = Path.Combine(Application.dataPath, "Resources", "Data", "Textures", pkg, "Cubemap");
                if (!Directory.Exists(abs))
                    continue;
                foreach (string disk in Directory.GetFiles(abs, "*.props.txt", SearchOption.AllDirectories))
                {
                    string rel = "Assets" + disk.Substring(Application.dataPath.Length).Replace('\\', '/');
                    if (!L2Ue2CubemapBuilder.TryBuildFromPropsAsset(rel, out string err))
                    {
                        fail++;
                        Debug.LogError("[CubemapImport] " + rel + ": " + err);
                        continue;
                    }
                    ok++;
                }
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
            AssetDatabase.SaveAssets();
        }

        Debug.Log("[CubemapImport] built " + ok + " cubemap(s), failed " + fail);
        EditorApplication.Exit(fail > 0 ? 1 : 0);
    }

    static HashSet<string> ParsePackages(string csv)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(csv))
            return set;
        foreach (string part in csv.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
            set.Add(part.Trim());
        return set;
    }
}
#endif