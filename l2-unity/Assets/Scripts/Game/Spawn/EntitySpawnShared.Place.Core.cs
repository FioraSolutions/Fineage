using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public static partial class EntitySpawnShared
{
    /// <summary>
    /// Identities waiting for walkable mesh after spawn (tile not in physics yet).
    /// </summary>
    static readonly HashSet<int> _awaitingWalkableGround = new HashSet<int>();

    public static GameObject AcquireNpcGameObject(
        ObjectPoolManager pool,
        GameObject prefab,
        EntityIdentity identity)
    {
        if (prefab == null)
            return null;

        ObjectType? poolType = null;
        if (identity.EntityType == EntityType.NPC)
            poolType = ObjectType.Npc;
        else if (identity.EntityType == EntityType.Monster)
            poolType = ObjectType.Monster;

        identity.RememberServerPosition();
        Vector3 serverPos = identity.ServerPosition;
        WorldPlacement.PlacementKind kind = identity.EntityType == EntityType.Monster
            ? WorldPlacement.PlacementKind.MonsterSpawn
            : WorldPlacement.PlacementKind.NpcSpawn;
        Vector3 placePos = WorldPlacement.Resolve(kind, serverPos);
        identity.Position = placePos;
        if (poolType.HasValue && pool != null)
        {
            ObjectType tag = poolType.Value;
            pool.AddPrefabToPool(tag, prefab, 1);
            GameObject pooled = pool.SpawnFromPool(tag, prefab);
            if (pooled != null)
            {
                WorldPlacement.ApplyPose(pooled, placePos, identity.Heading);
                L2OverheadAnchor.Invalidate(identity.Id);
                EnsureEntityClickArea(pooled);
                return pooled;
            }
        }

        bool prefabWasActive = prefab.activeSelf;
        if (prefabWasActive)
            prefab.SetActive(false);

        GameObject npcGo = Object.Instantiate(prefab, placePos, identity.Heading);
        WorldPlacement.ApplyPose(npcGo, placePos, identity.Heading);
        L2OverheadAnchor.Invalidate(identity.Id);

        if (prefabWasActive)
            prefab.SetActive(true);

        EnsureEntityClickArea(npcGo);
        return npcGo;
    }

    public static void Place(GameObject go, Transform parent, Vector3 position, Quaternion rotation, string name)
    {
        if (go == null)
            return;
        if (parent != null)
            go.transform.SetParent(parent);
        Vector3 grounded = WorldPlacement.Resolve(WorldPlacement.PlacementKind.WalkValidate, position);
        WorldPlacement.ApplyPose(go, grounded, rotation);
        if (!string.IsNullOrEmpty(name))
            go.transform.name = name;
    }

    public static void ReapplyGroundAfterActivate(GameObject go, EntityIdentity identity)
    {
        if (go == null || identity == null)
            return;
        if (PetSummonRise.IsRising(go))
            return;

        if (TryApplyGroundSnap(go, identity))
        {
            _awaitingWalkableGround.Remove(identity.Id);
            return;
        }

        EnsureAwaitWalkableGround(go, identity);
    }

    static void EnsureAwaitWalkableGround(GameObject go, EntityIdentity identity)
    {
        if (identity == null || !_awaitingWalkableGround.Add(identity.Id))
            return;

        MonoBehaviour host = go != null ? go.GetComponent<Entity>() : null;
        if (host == null)
            host = WorldApplyPacketServices.GameWorld;
        if (host == null)
        {
            _awaitingWalkableGround.Remove(identity.Id);
            return;
        }

        host.StartCoroutine(AwaitWalkableGroundSnap(go, identity));
    }

    /// <summary>
    /// Poll physics FixedUpdate until a walkable surface appears at the spawn XY
    /// (tile colliders join after additive load). No wall-clock delays.
    /// </summary>
    static IEnumerator AwaitWalkableGroundSnap(GameObject go, EntityIdentity identity)
    {
        int id = identity != null ? identity.Id : 0;
        try
        {
            while (go != null && identity != null)
            {
                yield return new WaitForFixedUpdate();
                if (go == null || identity == null)
                    yield break;
                if (PetSummonRise.IsRising(go))
                    yield break;
                if (TryApplyGroundSnap(go, identity))
                    yield break;

                // Tile mesh is present but outside snap tolerance — keep server Y.
                Vector3 reference = new Vector3(
                    go.transform.position.x,
                    identity.ServerPosition.y,
                    go.transform.position.z);
                if (WorldPlacement.HasAnyWalkableHit(reference))
                    yield break;
            }
        }
        finally
        {
            if (id != 0)
                _awaitingWalkableGround.Remove(id);
        }
    }
}
