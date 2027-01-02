using UnityEngine;

/// <summary>
/// Returns stuck bow arrows parented on a pawn skeleton to the arrow pool (or destroys them) on despawn / pool recycle.
/// </summary>
public static class EntityPawnStuckArrowCleanup
{
    public static void ClearForPawn(Entity entity)
    {
        if (entity == null)
            return;
        ClearUnderPawn(entity.transform);
    }

    public static void ClearUnderPawn(Transform pawnRoot)
    {
        if (pawnRoot == null)
            return;

        PooledInstance[] pooled = pawnRoot.GetComponentsInChildren<PooledInstance>(true);
        for (int i = 0; i < pooled.Length; i++)
        {
            PooledInstance instance = pooled[i];
            if (instance == null || instance.Type != ObjectType.Arrow)
                continue;
            ReleaseArrow(instance.gameObject);
        }
    }

    static void ReleaseArrow(GameObject arrow)
    {
        if (arrow == null)
            return;

        arrow.transform.SetParent(null, false);
        arrow.SetActive(false);
        if (ObjectPoolPacketServices.Pool != null
            && ObjectPoolPacketServices.Pool.ReturnToPool(ObjectType.Arrow, arrow))
        {
            return;
        }

        FineageObjectDestroy.Destroy(arrow);
    }
}