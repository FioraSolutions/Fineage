using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>
/// Per-slot <c>EnableCollision</c> from committed <c>StaticMesh/*.props.txt</c> (trimmed retail
/// Materials[]). The streaming collision index is a full USX export and can list extra slots or
/// disagree on duplicate material names after FBX submesh merge; props match what the bake imports.
/// </summary>
public static class L2StaticMeshCommittedCollisionSlots
{
    static readonly Regex SlotBlockRe = new Regex(
        @"Materials\[\d+\]\s*=\s*\{([^{}]*(?:\{[^{}]*\}[^{}]*)*)\}",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    static readonly Regex EnableCollisionRe = new Regex(
        @"EnableCollision\s*=\s*(true|false)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    static readonly Regex MaterialRe = new Regex(
        @"Material\s*=\s*(?<none>None|(?:Texture|Shader)'(?<path>[^']+)')",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static bool TryLoad(string meshRef, out L2Ue2StaticMeshCollisionSlot[] slots)
    {
        slots = null;
        if (string.IsNullOrEmpty(meshRef) || !TryResolvePropsPath(meshRef, out string propsPath))
            return false;
        if (!File.Exists(propsPath))
            return false;

        string text;
        try
        {
            text = File.ReadAllText(propsPath);
        }
        catch (Exception e)
        {
            Debug.LogError("[StaticMeshCollider] cannot read committed props " + propsPath + ": " + e.Message);
            return false;
        }

        var list = new List<L2Ue2StaticMeshCollisionSlot>();
        foreach (Match block in SlotBlockRe.Matches(text))
        {
            string body = block.Groups[1].Value;
            Match matMatch = MaterialRe.Match(body);
            string matName = string.Empty;
            if (matMatch.Success)
            {
                if (!matMatch.Groups["none"].Success
                    || !matMatch.Groups["none"].Value.Equals("None", StringComparison.OrdinalIgnoreCase))
                {
                    if (matMatch.Groups["path"].Success)
                        matName = L2Ue2MaterialChain.ShortName(matMatch.Groups["path"].Value);
                }
            }

            Match ecMatch = EnableCollisionRe.Match(body);
            if (!ecMatch.Success)
            {
                Debug.LogError("[StaticMeshCollider] " + meshRef + " props " + propsPath
                    + ": Materials slot missing EnableCollision");
                return false;
            }

            bool ec = ecMatch.Groups[1].Value.Equals("true", StringComparison.OrdinalIgnoreCase);
            list.Add(new L2Ue2StaticMeshCollisionSlot(matName, ec));
        }

        if (list.Count == 0)
            return false;

        slots = list.ToArray();
        return true;
    }

    static bool TryResolvePropsPath(string meshRef, out string propsPath)
    {
        propsPath = null;
        string[] parts = meshRef.Split('.');
        if (parts.Length < 2)
            return false;

        string meshName = parts[parts.Length - 1];
        string pkg = parts[parts.Length - 2];
        string staticMeshDir = Path.Combine(
            Application.dataPath,
            "Resources",
            "Data",
            "StaticMeshes",
            pkg,
            "StaticMesh");
        if (!Directory.Exists(staticMeshDir))
        {
            foreach (string child in Directory.GetDirectories(
                         Path.Combine(Application.dataPath, "Resources", "Data", "StaticMeshes")))
            {
                if (string.Equals(Path.GetFileName(child), pkg, StringComparison.OrdinalIgnoreCase))
                {
                    staticMeshDir = Path.Combine(child, "StaticMesh");
                    break;
                }
            }
        }

        if (!Directory.Exists(staticMeshDir))
            return false;

        string primary = Path.Combine(staticMeshDir, meshName + ".props.txt");
        if (File.Exists(primary))
        {
            propsPath = primary;
            return true;
        }

        string suffix01 = Path.Combine(staticMeshDir, meshName + "01.props.txt");
        if (File.Exists(suffix01))
        {
            propsPath = suffix01;
            return true;
        }

        return false;
    }
}