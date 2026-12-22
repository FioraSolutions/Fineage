#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static partial class L2AnimClipPipeline
{
    /// <summary>
    /// Batch-mode entry point for #2417: reimports listed FBX assets through the unified
    /// <see cref="L2TownNpcFbxImport.ConfigureMeterFbx"/> path (KeyframeReduction) and
    /// re-extracts matching sibling standalone .anim clips in place (preserving GUIDs).
    /// Set L2_RECOMPRESS_FBX_LIST to a text file with one Assets/.../*.fbx path per line.
    /// </summary>
    public static void RecompressFbxClipsCli()
    {
        bool ok = true;
        string summary;
        try
        {
            string listPath = Environment.GetEnvironmentVariable("L2_RECOMPRESS_FBX_LIST");
            if (string.IsNullOrWhiteSpace(listPath) || !File.Exists(listPath))
                throw new FileNotFoundException("L2_RECOMPRESS_FBX_LIST missing or not found: " + listPath);

            var fbxPaths = File.ReadAllLines(listPath)
                .Select(l => l.Trim())
                .Where(l => !string.IsNullOrEmpty(l) && !l.StartsWith("#", StringComparison.Ordinal))
                .ToList();

            summary = RecompressFbxClips(fbxPaths);
        }
        catch (Exception e)
        {
            summary = e.ToString();
            ok = false;
        }

        Debug.Log("[L2AnimClipRecompress] " + summary);
        EditorApplication.Exit(ok ? 0 : 1);
    }

    public static string RecompressFbxClips(IReadOnlyList<string> fbxPaths)
    {
        if (fbxPaths == null || fbxPaths.Count == 0)
            return "fbx=0 clipsUpdated=0 clipsSkipped=0";

        int fbxCount = 0;
        int clipsUpdated = 0;
        int clipsUnmatched = 0;
        long bytesBefore = 0;
        long bytesAfter = 0;

        for (int i = 0; i < fbxPaths.Count; i++)
        {
            string fbxPath = fbxPaths[i].Replace('\\', '/');
            if (!File.Exists(Path.GetFullPath(fbxPath)))
            {
                Debug.LogWarning("[L2AnimClipRecompress] Missing FBX: " + fbxPath);
                continue;
            }

            L2TownNpcFbxImport.ConfigureMeterFbx(fbxPath);
            L2TownNpcFbxImport.AssertMeterImporter(fbxPath);
            fbxCount++;

            var srcClips = AssetDatabase.LoadAllAssetsAtPath(fbxPath)
                .OfType<AnimationClip>()
                .Where(c => c != null && !c.name.StartsWith("__preview__", StringComparison.Ordinal))
                .ToList();
            if (srcClips.Count == 0)
                continue;

            string dir = Path.GetDirectoryName(fbxPath).Replace('\\', '/');
            string stem = Path.GetFileNameWithoutExtension(fbxPath);
            string absDir = Path.GetFullPath(dir);
            if (!Directory.Exists(absDir))
                continue;

            string[] existingAnimFiles = Directory.GetFiles(absDir, "*.anim", SearchOption.TopDirectoryOnly);
            Array.Sort(existingAnimFiles, StringComparer.Ordinal);

            // Build lookup maps from FBX sub-asset clips.
            var exactMap = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
            var seqMap = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
            var seqAmbiguous = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (AnimationClip src in srcClips)
            {
                string npcSafe = stem + ".ao_" + src.name.Replace('|', '_').Replace(' ', '_');
                string monSafe = stem + "." + src.name.Replace("|", "_").Replace("/", "_").Replace("\\", "_");
                string rawSafe = src.name.Replace("|", "_").Replace("/", "_").Replace("\\", "_").Replace(' ', '_');

                exactMap[npcSafe] = src;
                exactMap[monSafe] = src;
                exactMap[rawSafe] = src;

                string seq = NormalizeClipKey(src.name);
                if (!string.IsNullOrEmpty(seq))
                {
                    if (seqMap.ContainsKey(seq))
                        seqAmbiguous.Add(seq);
                    else
                        seqMap[seq] = src;
                }
            }

            foreach (string absAnim in existingAnimFiles)
            {
                string animName = Path.GetFileNameWithoutExtension(absAnim);
                string assetPath = dir + "/" + Path.GetFileName(absAnim);

                if (!exactMap.TryGetValue(animName, out AnimationClip src))
                {
                    string seq = NormalizeClipKey(animName);
                    if (string.IsNullOrEmpty(seq) || seqAmbiguous.Contains(seq) || !seqMap.TryGetValue(seq, out src))
                    {
                        Debug.LogWarning("[L2AnimClipRecompress] Unmatched .anim: " + assetPath);
                        clipsUnmatched++;
                        continue;
                    }
                }

                AnimationClip existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath);
                if (existing == null)
                {
                    clipsUnmatched++;
                    continue;
                }

                long before = new FileInfo(absAnim).Length;
                bytesBefore += before;

                string origName = existing.name;
                EditorUtility.CopySerialized(src, existing);
                existing.name = origName;
                PostProcessCreatureExportClip(existing);
                // Final strip may materialize m_EditorCurves; batch re-export persists YAML, so clear again (#2417).
                ClearEditorCurves(existing);
                EditorUtility.SetDirty(existing);
                clipsUpdated++;
            }

            AssetDatabase.SaveAssets();

            foreach (string absAnim in existingAnimFiles)
            {
                string animName = Path.GetFileNameWithoutExtension(absAnim);
                if (exactMap.ContainsKey(animName) ||
                    (!string.IsNullOrEmpty(NormalizeClipKey(animName))
                     && !seqAmbiguous.Contains(NormalizeClipKey(animName))
                     && seqMap.ContainsKey(NormalizeClipKey(animName))))
                {
                    bytesAfter += new FileInfo(absAnim).Length;
                }
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return string.Format(
            "fbx={0} clipsUpdated={1} clipsUnmatched={2} beforeMB={3:0.00} afterMB={4:0.00}",
            fbxCount,
            clipsUpdated,
            clipsUnmatched,
            bytesBefore / (1024.0 * 1024.0),
            bytesAfter / (1024.0 * 1024.0));
    }

    static string NormalizeClipKey(string name)
    {
        if (string.IsNullOrEmpty(name))
            return string.Empty;
        string s = name.ToLowerInvariant();
        int bar = s.LastIndexOf('|');
        if (bar >= 0 && bar + 1 < s.Length)
            s = s.Substring(bar + 1);
        int dotAo = s.LastIndexOf(".ao_", StringComparison.Ordinal);
        if (dotAo >= 0 && dotAo + 4 < s.Length)
            s = s.Substring(dotAo + 4);
        while (s.StartsWith("ao_", StringComparison.Ordinal))
            s = s.Substring(3);
        return s.Trim();
    }
}
#endif
