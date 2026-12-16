#if UNITY_EDITOR
using System;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Trims each StaticMesh/*.props.txt Materials[] list to the committed FBX submesh count (first N slots).
/// Unity -batchmode -quit -executeMethod L2StaticMeshPropsTrimCli.RunCli
/// </summary>
public static class L2StaticMeshPropsTrimCli
{
    static readonly Regex BlockRe = new Regex(
        @"Materials\[\d+\]\s*=\s*\{[^{}]*Material\s*=\s*[^}]+\}",
        RegexOptions.Compiled | RegexOptions.Singleline);

    public static void RunCli()
    {
        string root = "Assets/Resources/Data/StaticMeshes";
        int changed = 0;
        foreach (string fbx in Directory.GetFiles(root, "*.fbx", SearchOption.AllDirectories))
        {
            string meshName = Path.GetFileNameWithoutExtension(fbx);
            string propsDir = Path.Combine(Path.GetDirectoryName(fbx) ?? "", "StaticMesh");
            string propsPath = Path.Combine(propsDir, meshName + ".props.txt");
            if (!File.Exists(propsPath))
                continue;
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(fbx.Replace('\\', '/'));
            if (src == null)
                continue;
            MeshFilter mf = src.GetComponentInChildren<MeshFilter>();
            if (mf == null || mf.sharedMesh == null)
                continue;
            int submeshes = mf.sharedMesh.subMeshCount;
            string text = File.ReadAllText(propsPath);
            var blocks = BlockRe.Matches(text);
            if (blocks.Count == submeshes)
                continue;
            if (blocks.Count < submeshes)
            {
                throw new InvalidDataException("[PropsTrim] " + propsPath + " has " + blocks.Count
                    + " Material slots but " + fbx + " has " + submeshes + " submeshes");
            }
            var lines = new System.Collections.Generic.List<string>
            {
                "Materials[" + submeshes + "] =",
                "{",
            };
            for (int i = 0; i < submeshes; i++)
            {
                string block = blocks[i].Value;
                string inner = block.Substring(block.IndexOf('{') + 1, block.LastIndexOf('}') - block.IndexOf('{') - 1);
                lines.Add("    Materials[" + i + "] =");
                lines.Add("    {");
                foreach (string raw in inner.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
                    lines.Add("        " + raw.Trim());
                lines.Add("    }");
            }
            lines.Add("}");
            lines.Add("UseSimpleLineCollision = false");
            lines.Add("UseSimpleBoxCollision = false");
            lines.Add("UseSimpleKarmaCollision = false");
            lines.Add("UseVertexColor = false");
            lines.Add("InternalVersion = 0");
            lines.Add("");
            File.WriteAllText(propsPath, string.Join("\n", lines));
            changed++;
            Debug.Log("[PropsTrim] " + propsPath + " " + blocks.Count + " -> " + submeshes);
        }
        AssetDatabase.Refresh();
        Debug.Log("[PropsTrim] changed " + changed + " file(s)");
        EditorApplication.Exit(0);
    }
}
#endif