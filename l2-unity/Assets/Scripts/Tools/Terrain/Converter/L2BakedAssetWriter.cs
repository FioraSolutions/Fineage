#if (UNITY_EDITOR)
using System;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The one way a bake writes a mesh or material asset. A prefab, a MeshFilter and a MeshCollider hold the
/// asset by guid, so a bake must never delete the asset and create a new one at the same path: that mints a new
/// guid on every rebake and leaves every reference pointing at nothing (the 16_24 prefab lost its mesh that way).
/// The existing asset keeps its file and guid, and takes the new contents in place.
/// scripts/check-bake-asset-write-in-place.py keeps the other bake code from deleting assets again.
/// </summary>
public static class L2BakedAssetWriter
{
    /// <summary>
    /// Writes <paramref name="fresh"/> to <paramref name="path"/> and returns the asset that is stored there.
    /// New path: the object becomes the asset. Existing asset: its serialized data is replaced by
    /// <paramref name="fresh"/> and the existing object (same guid, same fileID) is returned, so callers must
    /// bind the returned object, not <paramref name="fresh"/>.
    /// </summary>
    public static T WriteInPlace<T>(T fresh, string path) where T : UnityEngine.Object
    {
        if (fresh == null)
            throw new ArgumentNullException(nameof(fresh), "bake asset to write at '" + path + "' is null");
        if (string.IsNullOrEmpty(path))
            throw new ArgumentException("bake asset path is empty for " + typeof(T).Name + " '" + fresh.name + "'", nameof(path));

        T existing = AssetDatabase.LoadAssetAtPath<T>(path);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(fresh, path);
            AssetDatabase.SaveAssets();
            return fresh;
        }

        if (!ReferenceEquals(existing, fresh))
            EditorUtility.CopySerialized(fresh, existing);
        EditorUtility.SetDirty(existing);
        AssetDatabase.SaveAssets();
        return existing;
    }
}
#endif
