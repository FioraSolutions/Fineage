using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>
/// Meshes used by Interlude pets / summons that must carry retail <c>soulshot1</c> / <c>soulshot2</c> attach aliases (#3053 PR2 D).
/// </summary>
public static class WeaponChargeBeastMeshCatalog
{
    public const string NpcgrpRelativePath = "Data/Meta/Npcgrp_Classic.txt";

    static readonly Regex MeshName = new Regex(@"mesh_name=\[([^\]]+)\]", RegexOptions.Compiled);
    static readonly Regex ClassName = new Regex(@"class_name=\[([^\]]+)\]", RegexOptions.Compiled);

    public static IEnumerable<string> EnumerateBeastChargeMeshes(string npcgrpText)
    {
        if (string.IsNullOrEmpty(npcgrpText))
            yield break;

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string[] lines = npcgrpText.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (line.IndexOf("npc_begin", StringComparison.Ordinal) < 0)
                continue;
            Match classMatch = ClassName.Match(line);
            Match meshMatch = MeshName.Match(line);
            if (!meshMatch.Success)
                continue;
            string mesh = meshMatch.Groups[1].Value.Trim();
            if (mesh.Length == 0 || !seen.Add(mesh))
                continue;
            string classToken = classMatch.Success ? classMatch.Groups[1].Value : string.Empty;
            if (!IsBeastChargeMesh(mesh, classToken))
                continue;
            yield return mesh;
        }
    }

    public static bool IsBeastChargeMesh(string mesh, string classToken)
    {
        if (string.IsNullOrEmpty(mesh))
            return false;
        if (mesh.IndexOf("pet_", StringComparison.OrdinalIgnoreCase) >= 0)
            return true;
        if (classToken.IndexOf(".pet_", StringComparison.OrdinalIgnoreCase) >= 0)
            return true;
        if (classToken.IndexOf("servitor", StringComparison.OrdinalIgnoreCase) >= 0)
            return true;
        if (mesh.IndexOf("strider", StringComparison.OrdinalIgnoreCase) >= 0)
            return true;
        return false;
    }

    public static bool HierarchyHasSoulshotAlias(Transform root)
    {
        if (root == null)
            return false;
        if (root.name.Equals("soulshot1", StringComparison.OrdinalIgnoreCase) ||
            root.name.Equals("soulshot2", StringComparison.OrdinalIgnoreCase))
            return true;
        for (int i = 0; i < root.childCount; i++)
        {
            if (HierarchyHasSoulshotAlias(root.GetChild(i)))
                return true;
        }

        return false;
    }

    public static string ReadNpcgrpText()
    {
        string path = Path.Combine(Application.streamingAssetsPath, NpcgrpRelativePath);
        return File.Exists(path) ? File.ReadAllText(path) : null;
    }
}