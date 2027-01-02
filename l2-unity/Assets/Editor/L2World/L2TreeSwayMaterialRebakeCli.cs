#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Rebakes every material referenced on a swaying mesh slot (#2004) through
/// <see cref="L2MaterialBuilder.RebakeCommittedShaderMaterial"/> and
/// <see cref="L2StaticMeshSwayMaterialMetadata"/>.
/// </summary>
public static class L2TreeSwayMaterialRebakeCli
{
    public static void RunCli()
    {
        L2StaticMeshMaterialRole.ReloadForEditor();
        L2StaticMeshSwayMaterialMetadata.ReloadForEditor();
        var propsPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var key in EnumerateSwayMaterialKeys())
        {
            if (!L2StaticMeshMaterialRole.TryGetRole(key.package, key.material, out string role))
                continue;
            if (role == L2StaticMeshMaterialRole.RoleActor)
                continue;
            try
            {
                string props = L2MaterialBuilder.ResolveShaderPropsPathForRoleEntry(key.package, key.material);
                propsPaths.Add(props.Replace('\\', '/'));
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[TreeSwayRebake] skip " + key.package + "." + key.material + ": " + ex.Message);
            }
        }

        int ok = 0;
        int fail = 0;
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (string propsAsset in propsPaths)
            {
                string disk = Path.Combine(Application.dataPath, "..", propsAsset);
                if (!File.Exists(disk))
                    continue;
                try
                {
                    L2MaterialBuilder.RebakeCommittedShaderMaterial(disk);
                    ok++;
                }
                catch (Exception ex)
                {
                    fail++;
                    Debug.LogError("[TreeSwayRebake] " + propsAsset + ": " + ex.Message);
                }
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
            AssetDatabase.SaveAssets();
        }

        Debug.Log("[TreeSwayRebake] rebaked " + ok + " props file(s), failed " + fail);
        EditorApplication.Exit(fail > 0 ? 1 : 0);
    }

    static IEnumerable<(string package, string material)> EnumerateSwayMaterialKeys()
    {
        string slotsPath = Path.Combine(Application.streamingAssetsPath,
            "Data/Meta/World/ue2-staticmesh-material-slots.tsv");
        string meshPath = Path.Combine(Application.streamingAssetsPath, L2StaticMeshSwayData.MeshTableRelative);
        if (!File.Exists(slotsPath) || !File.Exists(meshPath))
        {
            Debug.LogError("[TreeSwayRebake] missing sway tables");
            yield break;
        }

        var swayMeshes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string line in File.ReadAllLines(meshPath))
        {
            if (line.StartsWith("mesh\t", StringComparison.Ordinal))
                continue;
            string[] c = line.Split('\t');
            if (c.Length == 5 && c[2] == "1")
                swayMeshes.Add(c[0]);
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string line in File.ReadAllLines(slotsPath))
        {
            if (line.StartsWith("mesh\t", StringComparison.Ordinal) || line.Length == 0)
                continue;
            string[] c = line.Split('\t');
            if (c.Length < 8)
                continue;
            if (!swayMeshes.Contains(c[0]))
                continue;
            if (c[6] != "Shader" && c[6] != "Texture")
                continue;
            string[] parts = c[7].Split('.');
            if (parts.Length < 2)
                continue;
            string pkg = parts[0];
            string name = parts[parts.Length - 1];
            string dedup = pkg + "\t" + name;
            if (!seen.Add(dedup))
                continue;
            yield return (pkg, name);
        }
    }
}
#endif