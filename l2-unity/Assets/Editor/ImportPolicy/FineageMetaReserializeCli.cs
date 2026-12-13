#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// One-shot CI entry point behind issue #2211: rewrite every <c>.meta</c> under <c>Assets/</c> with the
/// serialization this Editor version writes, and stage only the files that changed.
///
/// <para>
/// The repository's metas were serialized by an older importer. Unity 6000 rewrites them on every
/// load (<c>buildTarget: iPhone</c> → <c>iOS</c>, <c>serializedVersion</c> 12→13, the Unity-6 sprite
/// fields), and a rewritten meta invalidates the artifact the restored <c>Library</c> holds — so
/// <c>Assets/Resources/Data</c> is imported from scratch on every run
/// (<c>local cache=0</c>, 1014–1589 s). Committing the normalized metas removes the rewrite.
/// </para>
///
/// <para>
/// <see cref="AssetDatabase.ForceReserializeAssets(IEnumerable{string}, ForceReserializeAssetsOptions)"/>
/// with <see cref="ForceReserializeAssetsOptions.ReserializeMetadata"/> touches only the meta text: no
/// asset is reimported and no importer is re-evaluated. That is the difference from letting a local
/// Editor rewrite the tree, which also re-applied the project's import policy and moved
/// <c>textureFormat</c> on 3803 metas (see the issue).
/// </para>
/// </summary>
public static class FineageMetaReserializeCli
{
    /// <summary>Output directory for the staged metas and the change list.</summary>
    const string OutDirEnv = "FINEAGE_META_RESERIALIZE_OUT";

    /// <summary>
    /// Assets per <c>ForceReserializeAssets</c> call. The tree holds ~147k assets and the call keeps the
    /// whole batch alive, so it is fed in chunks that stay well inside the runner's RAM.
    /// </summary>
    const int ChunkSize = 5000;

    public static void RunCli()
    {
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string assetsRoot = Path.Combine(projectRoot, "Assets");
        string outDir = Environment.GetEnvironmentVariable(OutDirEnv);
        if (string.IsNullOrEmpty(outDir))
            outDir = Path.Combine(projectRoot, "meta-reserialize-out");
        string stagedRoot = Path.Combine(outDir, "l2-unity", "Assets");

        var before = Snapshot(assetsRoot);
        Debug.Log($"[meta-reserialize] metas before: {before.Count}");

        var assets = AssetDatabase.FindAssets("", new[] { "Assets" })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(path => !string.IsNullOrEmpty(path))
            .ToArray();
        Debug.Log($"[meta-reserialize] assets to reserialize: {assets.Length}");

        for (int offset = 0; offset < assets.Length; offset += ChunkSize)
        {
            var chunk = assets.Skip(offset).Take(ChunkSize).ToArray();
            AssetDatabase.ForceReserializeAssets(chunk, ForceReserializeAssetsOptions.ReserializeMetadata);
        }

        AssetDatabase.SaveAssets();

        var after = Snapshot(assetsRoot);

        var changed = after
            .Where(kv => !before.TryGetValue(kv.Key, out var hash) || hash != kv.Value)
            .Select(kv => kv.Key)
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToList();
        var added = after.Keys.Except(before.Keys).OrderBy(p => p, StringComparer.Ordinal).ToList();
        var removed = before.Keys.Except(after.Keys).OrderBy(p => p, StringComparer.Ordinal).ToList();

        Debug.Log($"[meta-reserialize] metas after: {after.Count}; changed: {changed.Count}; "
            + $"added: {added.Count}; removed: {removed.Count}");

        // Stage only what changed, laid out the way it will sit in the repository, so the artifact is a
        // ~24k-file meta diff instead of the whole 81k-file tree.
        foreach (string meta in changed)
        {
            string relative = ToRepoRelative(projectRoot, meta);
            string target = Path.Combine(outDir, relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            File.Copy(meta, target, overwrite: true);
        }

        var lines = new List<string> { $"# changed: {changed.Count}; added: {added.Count}; removed: {removed.Count}" };
        lines.AddRange(changed.Select(p => $"M\t{ToRepoRelative(projectRoot, p)}"));
        lines.AddRange(added.Select(p => $"A\t{ToRepoRelative(projectRoot, p)}"));
        lines.AddRange(removed.Select(p => $"D\t{ToRepoRelative(projectRoot, p)}"));
        Directory.CreateDirectory(outDir);
        File.WriteAllLines(Path.Combine(outDir, "meta-reserialize-changed.txt"), lines);
        Debug.Log($"[meta-reserialize] staged {changed.Count} metas under {stagedRoot}");

        // An add or a delete is never a legitimate outcome of a re-serialization, so the job stops
        // instead of asking a human to notice it in the artifact.
        if (added.Count > 0 || removed.Count > 0)
        {
            Debug.LogError($"[meta-reserialize] meta set changed: added={added.Count}, removed={removed.Count}. "
                + "Reserialization must only rewrite existing metas.");
            EditorApplication.Exit(1);
            return;
        }

        EditorApplication.Exit(0);
    }

    /// <summary>
    /// Meta path → content hash. A missing meta is absent from the map, so an add or a delete shows up as
    /// a set difference rather than as a "change".
    /// </summary>
    static Dictionary<string, string> Snapshot(string assetsRoot)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string meta in Directory.EnumerateFiles(assetsRoot, "*.meta", SearchOption.AllDirectories))
        {
            using var sha = System.Security.Cryptography.SHA256.Create();
            map[meta] = Convert.ToHexString(sha.ComputeHash(File.ReadAllBytes(meta)));
        }

        return map;
    }

    static string ToRepoRelative(string projectRoot, string path)
    {
        // Path.GetRelativePath leaves separators platform-native; the artifact is consumed on Linux, so
        // normalize to the flow/git style the rest of the repo uses.
        return Path.GetRelativePath(projectRoot, path).Replace(Path.DirectorySeparatorChar, '/');
    }
}
#endif
