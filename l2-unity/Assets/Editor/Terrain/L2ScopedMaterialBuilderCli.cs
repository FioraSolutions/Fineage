#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Rebake Shader props under selected texture packages without scanning the whole tree
/// (RunSetupMaterials aborts on the first unrelated missing texture elsewhere).
/// Env: FINEAGE_MATERIAL_PACKAGES=pkg1,pkg2 (case-insensitive folder names under Data/Textures).
/// </summary>
public static class L2ScopedMaterialBuilderCli
{
    const string TexRoot = "Assets/Resources/Data/Textures";

    public static void RunCli()
    {
        HashSet<string> want = ParsePackages(Environment.GetEnvironmentVariable("FINEAGE_MATERIAL_PACKAGES"));
        if (want.Count == 0)
        {
            Debug.LogError("[ScopedMaterialBuilder] FINEAGE_MATERIAL_PACKAGES is empty");
            EditorApplication.Exit(1);
            return;
        }

        var propsPaths = new List<string>();
        string texAbs = Path.Combine(Application.dataPath, "Resources", "Data", "Textures");
        foreach (string dir in Directory.GetDirectories(texAbs))
        {
            string pkg = Path.GetFileName(dir);
            if (!want.Contains(pkg))
                continue;
            string shaderDir = Path.Combine(dir, "Shader");
            if (!Directory.Exists(shaderDir))
                continue;
            foreach (string file in Directory.GetFiles(shaderDir, "*.props.txt", SearchOption.AllDirectories))
            {
                string rel = file.Substring(texAbs.Length + 1).Replace('\\', '/');
                propsPaths.Add("Assets/Resources/Data/Textures/" + rel);
            }
        }

        bool requireRole = !string.Equals(
            Environment.GetEnvironmentVariable("FINEAGE_MATERIAL_REQUIRE_ROLE"),
            "0",
            StringComparison.Ordinal);
        L2StaticMeshMaterialRole.ReloadForEditor();
        propsPaths.Sort(StringComparer.OrdinalIgnoreCase);
        int ok = 0;
        int fail = 0;
        int skipped = 0;
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (string propsAsset in propsPaths)
            {
                string disk = Path.Combine(Application.dataPath, "..", propsAsset);
                if (!File.Exists(disk))
                    continue;
                if (requireRole)
                {
                    string pkg = L2StaticMeshMaterialRole.PackageFromResourcesPath(propsAsset);
                    string matName = Path.GetFileNameWithoutExtension(propsAsset).Replace(".props", string.Empty);
                    if (string.IsNullOrEmpty(pkg)
                        || !L2StaticMeshMaterialRole.TryGetRole(pkg, matName, out _))
                    {
                        skipped++;
                        continue;
                    }
                }
                try
                {
                    L2MaterialBuilder.RebakeCommittedShaderMaterial(disk);
                    ok++;
                }
                catch (Exception ex)
                {
                    fail++;
                    Debug.LogError("[ScopedMaterialBuilder] " + propsAsset + ": " + ex.Message);
                }
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
            AssetDatabase.SaveAssets();
        }

        int baseCreated = 0;
        AssetDatabase.StartAssetEditing();
        try
        {
            int before = CountMaterialsUnder(TexRoot, want);
            L2MaterialBuilder.CreateBaseMaterials(false, want);
            baseCreated = CountMaterialsUnder(TexRoot, want) - before;
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
            AssetDatabase.SaveAssets();
        }

        Debug.Log("[ScopedMaterialBuilder] rebaked " + ok + " shader material(s), failed " + fail
            + ", skipped " + skipped + " (no staticmesh role), base texture materials +=" + baseCreated
            + " across " + want.Count + " package(s)");
        EditorApplication.Exit(fail > 0 ? 1 : 0);
    }

    static int CountMaterialsUnder(string texRoot, HashSet<string> want)
    {
        int n = 0;
        string[] guids = AssetDatabase.FindAssets("t:Material", new[] { texRoot });
        for (int i = 0; i < guids.Length; i++)
        {
            string p = AssetDatabase.GUIDToAssetPath(guids[i]);
            string pkg = Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(p.Replace('\\', '/'))));
            if (want.Contains(pkg))
                n++;
        }
        return n;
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