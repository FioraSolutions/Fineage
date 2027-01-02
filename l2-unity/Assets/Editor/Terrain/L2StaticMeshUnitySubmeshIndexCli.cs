#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Writes retail FBX Unity <c>subMeshCount</c> for CI prefab material-slot guards (Refs #3541).
/// Unity -batchmode -quit -projectPath l2-unity -executeMethod L2StaticMeshUnitySubmeshIndexCli.RunCli
/// </summary>
public static class L2StaticMeshUnitySubmeshIndexCli
{
    const string IndexRelative =
        "Assets/StreamingAssets/Data/Meta/StaticMeshes/staticmesh-unity-submesh-index.tsv";

    public static void RunCli()
    {
        try
        {
            string path = Path.Combine(Application.dataPath, "..", IndexRelative).Replace('\\', '/');
            WriteIndex(path);
            AssetDatabase.Refresh();
            Debug.Log("[L2StaticMeshUnitySubmeshIndexCli] wrote " + IndexRelative);
            EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            Debug.LogError("[L2StaticMeshUnitySubmeshIndexCli] " + ex);
            EditorApplication.Exit(1);
        }
    }

    public static void WriteIndex(string outputPath)
    {
        string[] guids = AssetDatabase.FindAssets("t:Model", new[] { "Assets/Resources/Data/StaticMeshes" });
        var rows = new List<(string meshRef, int subMeshCount)>(guids.Length);
        var failures = new List<string>();

        foreach (string guid in guids)
        {
            string assetPath = AssetDatabase.GUIDToAssetPath(guid).Replace('\\', '/');
            if (!assetPath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
                continue;
            string pkg = Path.GetFileName(Path.GetDirectoryName(assetPath) ?? "");
            string meshName = Path.GetFileNameWithoutExtension(assetPath);
            if (string.IsNullOrEmpty(pkg) || string.IsNullOrEmpty(meshName))
                continue;
            string meshRef = pkg + "." + meshName;

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null)
            {
                failures.Add(meshRef + ": failed to load " + assetPath);
                continue;
            }

            int count = 0;
            foreach (MeshFilter mf in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null)
                    continue;
                count = Math.Max(count, mf.sharedMesh.subMeshCount);
            }

            if (count <= 0)
            {
                failures.Add(meshRef + ": no MeshFilter/sharedMesh with subMeshCount > 0 on " + assetPath);
                continue;
            }

            rows.Add((meshRef, count));
        }

        if (failures.Count > 0)
        {
            throw new InvalidOperationException(
                "[L2StaticMeshUnitySubmeshIndexCli] " + failures.Count + " FBX load failure(s):\n"
                + string.Join("\n", failures));
        }

        rows.Sort((a, b) => string.Compare(a.meshRef, b.meshRef, StringComparison.Ordinal));
        var sb = new StringBuilder();
        sb.AppendLine("meshRef\tsubMeshCount");
        foreach (var row in rows)
            sb.Append(row.meshRef).Append('\t').Append(row.subMeshCount).Append('\n');

        Directory.CreateDirectory(Path.GetDirectoryName(outputPath) ?? ".");
        File.WriteAllText(outputPath, sb.ToString(), new UTF8Encoding(false));
    }
}
#endif