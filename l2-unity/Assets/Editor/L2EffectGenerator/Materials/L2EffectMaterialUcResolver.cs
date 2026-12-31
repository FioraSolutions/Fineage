#if UNITY_EDITOR
using System;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>Maps effect emitter <c>.mat</c> assets to their <c>.uc</c> emitter definitions.</summary>
public static class L2EffectMaterialUcResolver
{
    static readonly Regex SubMatSuffixRx = new Regex(@"_sub(?<slot>\d+)$", RegexOptions.Compiled);

    public const string EffectsRoot = "Assets/Resources/Data/Effects";

    public static string ResolveUcDiskPathForMatAssetPath(string matAssetPath)
    {
        if (string.IsNullOrWhiteSpace(matAssetPath))
        {
            return null;
        }

        string matDisk = Path.GetFullPath(Path.Combine(Application.dataPath, "..", matAssetPath));
        string matDir = Path.GetDirectoryName(matDisk);
        if (matDir == null || !Directory.Exists(matDir))
        {
            return null;
        }

        return ResolveUcDiskPathForMatDirectory(matDir);
    }

    public static string ResolveUcDiskPathForMatDirectory(string matDir)
    {
        string folderName = Path.GetFileName(matDir);
        string[] local = Directory.GetFiles(matDir, "*.uc");
        if (local.Length > 0)
        {
            return local[0];
        }

        string nested = Path.Combine(matDir, folderName + ".uc");
        if (File.Exists(nested))
        {
            return nested;
        }

        string parent = Directory.GetParent(matDir)?.FullName;
        if (parent != null)
        {
            string parentUc = Path.Combine(parent, folderName + ".uc");
            if (File.Exists(parentUc))
            {
                return parentUc;
            }
        }

        return null;
    }

    public static bool TryResolveEmitterForMatAsset(
        string matAssetPath,
        out UcFileInfo fileInfo,
        out UcEmitterDefinition emitter,
        out string ucDiskPath,
        out string reason)
    {
        fileInfo = null;
        emitter = null;
        ucDiskPath = null;
        reason = null;

        if (string.IsNullOrWhiteSpace(matAssetPath))
        {
            reason = "empty mat path";
            return false;
        }

        ucDiskPath = ResolveUcDiskPathForMatAssetPath(matAssetPath);
        if (ucDiskPath == null)
        {
            reason = "no matching .uc for mat directory";
            return false;
        }

        string matDisk = Path.GetFullPath(Path.Combine(Application.dataPath, "..", matAssetPath));
        string emitterBaseName = Path.GetFileNameWithoutExtension(matDisk);
        Match sub = SubMatSuffixRx.Match(emitterBaseName);
        if (sub.Success)
        {
            emitterBaseName = emitterBaseName.Substring(0, sub.Index);
        }

        fileInfo = L2EffectUcEmitterParser.ParseFileText(File.ReadAllText(ucDiskPath));
        emitter = fileInfo.Emitters.Find(
            e => string.Equals(e.EmitterName, emitterBaseName, StringComparison.Ordinal));
        if (emitter == null)
        {
            reason = "emitter '" + emitterBaseName + "' not found in UC";
            return false;
        }

        return true;
    }
}
#endif