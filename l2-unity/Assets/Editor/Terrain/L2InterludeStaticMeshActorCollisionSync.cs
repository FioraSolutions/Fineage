#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Attaches <see cref="L2InterludeStaticMeshActorCollision"/> from a tile t3d onto
/// baked StaticMeshes.prefab instances (by actor name or mesh ref + placement pose).
/// </summary>
public static class L2InterludeStaticMeshActorCollisionSync
{
    const float PosTolerance = 1.5f;

    public static int SyncPrefab(GameObject prefabRoot, string tileId)
    {
        L2StaticMeshActor actorSet = L2T3dStaticMeshActorImporter.GetL2StaticMeshActor(tileId);
        if (actorSet?.staticMeshes == null || actorSet.staticMeshes.Count == 0)
            return 0;

        var actors = actorSet.staticMeshes;
        var used = new bool[actors.Count];
        int attached = 0;
        foreach (MeshFilter mf in prefabRoot.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf == null || mf.sharedMesh == null)
                continue;
            string meshRef = L2StaticMeshActorRef.GetMeshRef(mf.gameObject);
            if (meshRef.IndexOf('.') < 0)
                continue;
            if (L2InterludeStaticMeshColliders.IsRenderOnlyLod(meshRef))
                continue;
            int matchIndex = FindByActorName(actors, used, mf.gameObject.name);
            bool consumed = matchIndex >= 0;
            if (matchIndex < 0)
                matchIndex = FindMatchIndex(actors, used, meshRef, mf.transform);
            if (matchIndex < 0)
                matchIndex = FindAnyByMeshRef(actors, meshRef);
            if (matchIndex < 0)
            {
                throw new System.InvalidOperationException("[Colliders] StaticMeshes.prefab orphan: mesh "
                    + meshRef + " object '" + mf.gameObject.name + "' at local " + mf.transform.localPosition
                    + " is not in Meta/" + tileId + ".t3d (legacy JSON drift — rebuild StaticMeshes from t3d only)");
            }
            if (consumed)
                used[matchIndex] = true;
            L2StaticMesh match = actors[matchIndex];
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

    static int FindByActorName(IList<L2StaticMesh> actors, bool[] used, string actorName)
    {
        if (string.IsNullOrEmpty(actorName))
            return -1;
        for (int i = 0; i < actors.Count; i++)
        {
            if (used[i])
                continue;
            if (string.Equals(actors[i].actorName, actorName, System.StringComparison.Ordinal))
                return i;
        }
        return -1;
    }

    static int FindMatchIndex(IList<L2StaticMesh> actors, bool[] used, string meshRef, Transform t)
    {
        int namedUnused = 0;
        int loneIndex = -1;
        for (int i = 0; i < actors.Count; i++)
        {
            if (used[i] || !string.Equals(actors[i].staticMesh, meshRef, System.StringComparison.Ordinal))
                continue;
            namedUnused++;
            loneIndex = i;
        }
        if (namedUnused == 0)
            return -1;
        if (namedUnused == 1)
            return loneIndex;

        int bestIndex = -1;
        float bestDist = float.MaxValue;
        for (int i = 0; i < actors.Count; i++)
        {
            if (used[i])
                continue;
            L2StaticMesh a = actors[i];
            if (!string.Equals(a.staticMesh, meshRef, System.StringComparison.Ordinal))
                continue;
            Vector3 expected = ExpectedLocalPosition(a);
            float d = (t.localPosition - expected).sqrMagnitude;
            if (d < bestDist)
            {
                bestDist = d;
                bestIndex = i;
            }
        }
        if (bestIndex < 0 || bestDist > PosTolerance * PosTolerance)
        {
            throw new System.InvalidOperationException("[Colliders] ambiguous StaticMeshActor match for " + meshRef
                + " at local " + t.localPosition + " (best dist² " + bestDist + ")");
        }
        return bestIndex;
    }

    static int FindAnyByMeshRef(IList<L2StaticMesh> actors, string meshRef)
    {
        for (int i = 0; i < actors.Count; i++)
        {
            if (string.Equals(actors[i].staticMesh, meshRef, System.StringComparison.Ordinal))
                return i;
        }
        return -1;
    }

    static Vector3 ExpectedLocalPosition(L2StaticMesh mesh)
    {
        L2Ue2ActorXform.Pose pose = L2Ue2ActorXform.Evaluate(
            new Vector3(mesh.x, mesh.y, mesh.z),
            mesh.eulerAngles,
            mesh.prePivot,
            mesh.scaleX != 0f ? mesh.scaleX : mesh.scale,
            mesh.drawScale3D,
            mesh.hasDrawScale3D,
            L2MapStaticMeshBuilder.MeshLocalYawFix,
            Quaternion.identity,
            Vector3.one,
            mesh.staticMesh);
        return pose.position;
    }
}
#endif