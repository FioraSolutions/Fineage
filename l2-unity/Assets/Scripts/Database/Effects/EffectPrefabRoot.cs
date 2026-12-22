using System;
using UnityEngine;

/// <summary>
/// GlobalEffect rows reference a prefab asset root (<see cref="GameObject"/>).
/// Playable art is the single <see cref="BaseEffect"/> on that root.
/// </summary>
public static class EffectPrefabRoot
{
    public static BaseEffect RequireSingleBaseEffect(
        GameObject prefabAssetRoot,
        int globalEffectRowId,
        string prefabAssetPathForError)
    {
        if (prefabAssetRoot == null)
        {
            throw new InvalidOperationException(
                "[EffectPrefabRoot] null prefab root globalEffectRowId=" + globalEffectRowId +
                " path=" + prefabAssetPathForError);
        }

        BaseEffect[] onRoot = prefabAssetRoot.GetComponents<BaseEffect>();
        if (onRoot.Length != 1)
        {
            throw new InvalidOperationException(
                "[EffectPrefabRoot] expected exactly one BaseEffect on prefab root, found " +
                onRoot.Length + " globalEffectRowId=" + globalEffectRowId +
                " path=" + prefabAssetPathForError);
        }

        return onRoot[0];
    }
}