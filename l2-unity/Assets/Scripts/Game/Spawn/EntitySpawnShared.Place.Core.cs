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
        identity.NoteLastValidGroundY(placePos.y);
        identity.SetServerPosition(NpcPawnGroundingAuthority.ReplicateGroundedServerPosition(serverPos, placePos));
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
        MotionGraphAvatar.EnsureForBarePawn(npcGo);
        WorldPlacement.ApplyPose(npcGo, placePos, identity.Heading);
        L2OverheadAnchor.Invalidate(identity.Id);

        if (prefabWasActive)
            prefab.SetActive(true);

        EnsureEntityClickArea(npcGo);
        return npcGo;
    }

    /// <summary>Parent + name only; the pose comes from the placement rule of the pawn kind.</summary>
    public static void AdoptPawn(GameObject go, Transform parent, string name)
    {
        if (go == null)
            return;
        if (parent != null)
            go.transform.SetParent(parent);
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

                // Tile mesh is present but outside snap tolerance — keep server Y and report loudly (#2529).
                Vector3 reference = new Vector3(
                    go.transform.position.x,
                    identity.ServerPosition.y,
                    go.transform.position.z);
                if (WorldPlacement.HasAnyWalkableHit(reference))
                {
                    LogOutOfToleranceNpcGround(identity, reference);
                    yield break;
                }
            }
        }
        finally
        {
            if (id != 0)
                _awaitingWalkableGround.Remove(id);
        }
    }

    static readonly List<float> _npcGroundDiagYs = new List<float>(16);

    static void LogOutOfToleranceNpcGround(EntityIdentity identity, Vector3 reference)
    {
        WorldPlacement.ProbeWalkableYs(reference, _npcGroundDiagYs);
        string nearest = WorldGrounding.TryGetNearestWalkableY(reference.y, _npcGroundDiagYs, out float nearestY)
            ? "nearestWalkableY=" + nearestY.ToString("F3")
            : "nearestWalkableY=<none>";
        Vector3 l2 = VectorUtils.ConvertPosUnityToL2j(reference);
        Debug.LogError(
            "[EntitySpawnShared] NPC ground snap out of tolerance (>"
            + WorldGrounding.SnapToleranceMeters.ToString("F1")
            + " m) npcId=" + identity.NpcId
            + " objectId=" + identity.Id
            + " name='" + identity.Name + "'"
            + " tile=" + VectorUtils.GetSwMapName(l2)
            + " serverY=" + reference.y.ToString("F3")
            + " " + nearest
            + " unity=(" + reference.x.ToString("F2") + "," + reference.z.ToString("F2") + ")");
    }
}
