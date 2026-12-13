#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// One-shot CI entry point behind issue #2211: rewrite every asset under <c>Assets/</c> with the meta
/// serialization this Editor version writes.
///
/// <para>
/// The repository's metas were serialized by an older importer. Unity 6000 rewrites them on every load
/// (<c>buildTarget: iPhone</c> → <c>iOS</c>, <c>serializedVersion</c> 12→13, the Unity-6 sprite fields),
/// and a rewritten meta no longer matches the artifact the restored <c>Library</c> holds — so
/// <c>Assets/Resources/Data</c> is imported from scratch on every run (<c>local cache=0</c>,
/// 1014–1589 s). Committing the normalized metas removes the rewrite and with it the full reimport.
/// </para>
///
/// <para>
/// The diff against the repository is computed on the host after this run, not here: the metas on disk
/// have already been rewritten by the import that happens before an <c>executeMethod</c> is reached, so
/// only git <c>HEAD</c> can say what the pre-run tree actually was. This method therefore does one
/// thing — reserialize — and exits.
/// </para>
/// </summary>
public static class FineageMetaReserializeCli
{
    /// <summary>
    /// Assets per <c>ForceReserializeAssets</c> call. The tree holds ~81k assets and the call keeps the
    /// whole batch alive, so it is fed in chunks that stay well inside the runner's RAM.
    /// </summary>
    const int ChunkSize = 5000;

    public static void RunCli()
    {
        var assets = AssetDatabase.FindAssets("", new[] { "Assets" })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(path => !string.IsNullOrEmpty(path))
            .ToArray();
        Debug.Log($"[meta-reserialize] assets to reserialize: {assets.Length}");

        for (int offset = 0; offset < assets.Length; offset += ChunkSize)
        {
            var chunk = assets.Skip(offset).Take(ChunkSize).ToArray();
            AssetDatabase.ForceReserializeAssets(chunk, ForceReserializeAssetsOptions.ReserializeMetadata);
            Debug.Log($"[meta-reserialize] reserialized {offset + chunk.Length}/{assets.Length}");
        }

        AssetDatabase.SaveAssets();
        Debug.Log("[meta-reserialize] done");

        EditorApplication.Exit(0);
    }
}
#endif
