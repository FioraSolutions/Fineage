#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Batch-create LineageWeaponsTex shield materials after PNG import (Refs #2844).
/// Unity.exe -batchmode -projectPath l2-unity -quit -executeMethod L2WeaponShieldTextureEnsureCli.Run
/// Optional: FINEAGE_SHIELD_TEX_LIST=/path/to/stems.txt (one stem per line, no extension).
/// </summary>
public static class L2WeaponShieldTextureEnsureCli
{
    public static void Run()
    {
        string listPath = Environment.GetEnvironmentVariable("FINEAGE_SHIELD_TEX_LIST");
        if (string.IsNullOrWhiteSpace(listPath) || !File.Exists(listPath))
        {
            Debug.LogError("[L2WeaponShieldTextureEnsureCli] FINEAGE_SHIELD_TEX_LIST must point at a stem list file.");
            EditorApplication.Exit(1);
            return;
        }

        int ok = 0;
        int fail = 0;
        foreach (string raw in File.ReadAllLines(listPath))
        {
            string stem = raw.Trim();
            if (string.IsNullOrEmpty(stem) || stem.StartsWith("#", StringComparison.Ordinal))
                continue;
            if (L2WeaponPrefabBuilder.TryEnsureMaterialForTextureStem(stem))
                ok++;
            else
            {
                fail++;
                Debug.LogError("[L2WeaponShieldTextureEnsureCli] failed to ensure material for stem=" + stem);
            }
        }

        AssetDatabase.SaveAssets();
        Debug.Log("[L2WeaponShieldTextureEnsureCli] ok=" + ok + " fail=" + fail);
        if (fail > 0)
            EditorApplication.Exit(1);
    }
}
#endif