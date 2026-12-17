#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Attaches <see cref="L2InterludeStaticMeshActorCollision"/> from a tile t3d onto
/// baked StaticMeshes.prefab instances (1:1 by StaticMeshActor Name= from t3d).
/// </summary>
public static class L2InterludeStaticMeshActorCollisionSync
{
    public static int SyncPrefab(GameObject prefabRoot, string tileId, string staticMeshesPrefabPath = null)
    {
        string prefabPath = staticMeshesPrefabPath ?? ("Assets/Resources/Data/Maps/" + tileId + "/StaticMeshes.prefab");
        string t3dAssetPath = L2InterludeMapPaths.T3dAssetPath(tileId);
        foreach (MeshFilter mf in prefabRoot.GetComponentsInChildren<MeshFilter>(true))
            L2InterludeOfficialWaterSheet.RequireMarkerOrThrow(tileId, mf, prefabPath);

        L2StaticMeshActor actorSet = L2T3dStaticMeshActorImporter.GetL2StaticMeshActor(tileId);
        int prefabPlacementCount = CountBakedPlacements(prefabRoot);
        if (actorSet?.staticMeshes == null || actorSet.staticMeshes.Count == 0)
        {
            if (prefabPlacementCount > 0)
            {
                throw new System.InvalidOperationException("[Colliders] tile " + tileId
                    + " has StaticMeshes.prefab with " + prefabPlacementCount + " placement(s) but "
                    + t3dAssetPath + " lists zero StaticMeshActor entries");
            }
            return 0;
        }

        var actors = actorSet.staticMeshes;
        var used = new bool[actors.Count];
        int attached = 0;
        foreach (MeshFilter mf in prefabRoot.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf == null || mf.sharedMesh == null)
                continue;
            if (L2WaterVolumeSurface.IsInWaterVolumeSubtree(mf.gameObject))
                continue;
            string meshRef = RequireQualifiedMeshRef(mf.gameObject, tileId);
            if (L2InterludeStaticMeshColliders.IsRenderOnlyLod(meshRef))
                continue;

            string actorName = mf.gameObject.name;
            int matchIndex = FindByActorName(actors, used, actorName);
            if (matchIndex < 0)
            {
                throw new System.InvalidOperationException("[Colliders] StaticMeshes.prefab orphan: object '"
                    + actorName + "' meshRef " + meshRef + " at local " + mf.transform.localPosition
                    + " has no StaticMeshActor Name=" + actorName + " in " + t3dAssetPath);
            }
            used[matchIndex] = true;
            L2StaticMesh match = actors[matchIndex];
            if (!string.Equals(match.staticMesh, meshRef, System.StringComparison.Ordinal))
            {
                throw new System.InvalidOperationException("[Colliders] StaticMeshes.prefab actor '" + actorName
                    + "' meshRef " + meshRef + " does not match t3d StaticMesh " + match.staticMesh + " (tile "
                    + tileId + ")");
            }

            var flags = mf.GetComponent<L2InterludeStaticMeshActorCollision>();
            if (flags == null)
            {
                flags = mf.gameObject.AddComponent<L2InterludeStaticMeshActorCollision>();
                attached++;
            }
            flags.meshRef = match.staticMesh;
            flags.CopyFrom(match.collision);
        }
        return attached;
    }

    static int CountBakedPlacements(GameObject prefabRoot)
    {
        int count = 0;
        foreach (MeshFilter mf in prefabRoot.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf == null || mf.sharedMesh == null)
                continue;
            if (L2WaterVolumeSurface.IsInWaterVolumeSubtree(mf.gameObject))
                continue;
            string meshRef = L2StaticMeshActorRef.GetMeshRef(mf.gameObject);
            if (string.IsNullOrEmpty(meshRef) || meshRef.IndexOf('.') < 0)
                continue;
            if (L2InterludeStaticMeshColliders.IsRenderOnlyLod(meshRef))
                continue;
            count++;
        }
        return count;
    }

    static string RequireQualifiedMeshRef(GameObject go, string tileId)
    {
        string meshRef = L2StaticMeshActorRef.GetMeshRef(go);
        if (string.IsNullOrEmpty(meshRef) || meshRef.IndexOf('.') < 0)
        {
            throw new System.InvalidOperationException("[Colliders] tile " + tileId + " object '" + go.name
                + "' has unqualified meshRef '" + meshRef + "' (expected Package.Mesh)");
        }
        return meshRef;
    }

    static int FindByActorName(IList<L2StaticMesh> actors, bool[] used, string actorName)
    {
        if (string.IsNullOrEmpty(actorName))
            return -1;
        int found = -1;
        for (int i = 0; i < actors.Count; i++)
        {
            if (!string.Equals(actors[i].actorName, actorName, System.StringComparison.Ordinal))
                continue;
            if (used[i])
            {
                throw new System.InvalidOperationException("[Colliders] duplicate StaticMeshActor Name="
                    + actorName + " in t3d and prefab");
            }
            if (found >= 0)
            {
                throw new System.InvalidOperationException("[Colliders] ambiguous StaticMeshActor Name="
                    + actorName + " in Meta t3d (" + actors[found].staticMesh + " vs " + actors[i].staticMesh + ")");
            }
            found = i;
        }
        return found;
    }
}
#endif