#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// When a StaticMesh FBX has fewer submeshes than Materials[] in the dump-derived props,
/// rebuild the props Materials[] block to match submesh order using imported material names
/// (not blind index truncation). Throws when a submesh material cannot be matched to a dump slot.
/// Unity -batchmode -quit -executeMethod L2StaticMeshPropsAlignSubmeshesCli.RunCli
/// </summary>
public static class L2StaticMeshPropsAlignSubmeshesCli
{
    static readonly Regex MaterialLineRe = new Regex(
        @"Material\s*=\s*(?:None|([A-Za-z_][A-Za-z0-9_]*)'([^']*)')",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);
    static readonly Regex BlockRe = new Regex(
        @"Materials\[\d+\]\s*=\s*\{[^{}]*Material\s*=\s*[^}]+\}",
        RegexOptions.Compiled | RegexOptions.Singleline);

    public static void RunCli()
    {
        string root = "Assets/Resources/Data/StaticMeshes";
        int changed = 0;
        int failed = 0;
        foreach (string fbx in Directory.GetFiles(root, "*.fbx", SearchOption.AllDirectories))
        {
            try
            {
            string meshName = Path.GetFileNameWithoutExtension(fbx);
            string propsPath = Path.Combine(Path.GetDirectoryName(fbx) ?? "", "StaticMesh", meshName + ".props.txt");
            if (!File.Exists(propsPath))
                continue;
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(fbx.Replace('\\', '/'));
            if (src == null)
                throw new InvalidOperationException("[PropsAlign] cannot load FBX " + fbx);
            MeshFilter mf = src.GetComponentInChildren<MeshFilter>();
            MeshRenderer mr = src.GetComponentInChildren<MeshRenderer>();
            if (mf == null || mf.sharedMesh == null || mr == null)
                throw new InvalidOperationException("[PropsAlign] " + fbx + " has no MeshFilter/MeshRenderer");
            int submeshes = mf.sharedMesh.subMeshCount;
            Material[] mats = mr.sharedMaterials;
            if (mats == null || mats.Length != submeshes)
            {
                throw new InvalidDataException("[PropsAlign] " + fbx + " renderer materials " + (mats?.Length ?? 0)
                    + " != submesh count " + submeshes);
            }

            string text = File.ReadAllText(propsPath);
            MatchCollection blocks = BlockRe.Matches(text);
            if (blocks.Count == submeshes)
                continue;
            if (blocks.Count < submeshes)
            {
                throw new InvalidDataException("[PropsAlign] " + propsPath + " has " + blocks.Count
                    + " Material slot(s) but " + fbx + " has " + submeshes + " submesh(es)");
            }

            var slotBlocks = new List<string>(blocks.Count);
            for (int b = 0; b < blocks.Count; b++)
                slotBlocks.Add(blocks[b].Value);

            var picked = new List<string>(submeshes);
            var usedSlot = new bool[slotBlocks.Count];
            for (int sub = 0; sub < submeshes; sub++)
            {
                string matName = mats[sub] != null ? mats[sub].name : null;
                if (string.IsNullOrEmpty(matName))
                {
                    throw new InvalidDataException("[PropsAlign] " + fbx + " submesh " + sub + " has null material");
                }
                int match = TrySlotIndexFromImporterName(matName, slotBlocks.Count, usedSlot);
                if (match < 0)
                    match = FindSlotForMaterialName(slotBlocks, usedSlot, matName);
                if (match < 0)
                {
                    throw new InvalidDataException("[PropsAlign] " + fbx + " submesh " + sub + " material '"
                        + matName + "' has no matching Material= in " + propsPath + " (" + slotBlocks.Count + " slots)");
                }
                usedSlot[match] = true;
                picked.Add(slotBlocks[match]);
            }

            int tailStart = text.IndexOf("UseSimpleLineCollision", StringComparison.Ordinal);
            string tail = tailStart >= 0 ? text.Substring(tailStart) : "";
            var lines = new List<string> { "Materials[" + submeshes + "] =", "{" };
            for (int i = 0; i < picked.Count; i++)
            {
                string block = picked[i];
                string inner = block.Substring(block.IndexOf('{') + 1, block.LastIndexOf('}') - block.IndexOf('{') - 1);
                lines.Add("    Materials[" + i + "] =");
                lines.Add("    {");
                foreach (string raw in inner.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
                    lines.Add("        " + raw.Trim());
                lines.Add("    }");
            }
            lines.Add("}");
            if (!string.IsNullOrEmpty(tail))
                lines.Add(tail.TrimEnd());
            lines.Add("");
            File.WriteAllText(propsPath, string.Join("\n", lines));
            changed++;
            Debug.Log("[PropsAlign] " + propsPath + " " + blocks.Count + " -> " + submeshes + " (by material name)");
            }
            catch (Exception ex)
            {
                failed++;
                Debug.LogError("[PropsAlign] " + fbx + ": " + ex.Message);
            }
        }
        AssetDatabase.Refresh();
        Debug.Log("[PropsAlign] changed " + changed + " file(s); failed " + failed);
        EditorApplication.Exit(failed > 0 ? 1 : 0);
    }

    /// <summary>Unity default FBX importer names: material_0, material_1, …</summary>
    static int TrySlotIndexFromImporterName(string materialName, int slotCount, bool[] used)
    {
        if (!materialName.StartsWith("material_", StringComparison.OrdinalIgnoreCase))
            return -1;
        if (!int.TryParse(materialName.Substring("material_".Length), out int idx))
            return -1;
        if (idx < 0 || idx >= slotCount || used[idx])
            return -1;
        return idx;
    }

    static string NormalizeImporterMaterialName(string materialName)
    {
        if (string.IsNullOrEmpty(materialName))
            return materialName;
        if (materialName.EndsWith("_L", StringComparison.OrdinalIgnoreCase)
            && materialName.Length > 2)
            materialName = materialName.Substring(0, materialName.Length - 2);
        while (materialName.Length > 1 && char.IsDigit(materialName[materialName.Length - 1]))
            materialName = materialName.Substring(0, materialName.Length - 1);
        return materialName.ToLowerInvariant();
    }

    static int FindSlotForMaterialName(List<string> slotBlocks, bool[] used, string materialName)
    {
        string want = NormalizeImporterMaterialName(materialName);
        for (int i = 0; i < slotBlocks.Count; i++)
        {
            if (used[i])
                continue;
            Match m = MaterialLineRe.Match(slotBlocks[i]);
            if (!m.Success || m.Groups[2].Value.Length == 0)
                continue;
            string path = m.Groups[2].Value;
            string shortName = path.Substring(path.LastIndexOf('.') + 1);
            if (NormalizeImporterMaterialName(shortName) != want
                && NormalizeImporterMaterialName(path) != want)
                continue;
            return i;
        }
        return -1;
    }
}
#endif