using System;
using System.Collections.Generic;
using UnityEngine;

public partial class ObjectPoolManager : AbstractPoolManager, IPoolManager
{
    private bool PrepareObjectForReturn(GameObject objectToReturn, ObjectType tag)
    {
        Transform parent = EnsurePoolSlot(tag, pools, poolParent);
        if (parent == null)
        {
            return false;
        }

        PooledInstance pooled = objectToReturn.GetComponent<PooledInstance>();
        if (PooledNpcAnimatorLifecycle.AppliesTo(tag))
        {
            PooledNpcAnimatorLifecycle.DisposeMotionGraphs(objectToReturn);
            Entity pooledEntity = objectToReturn.GetComponent<Entity>();
            if (pooledEntity == null)
            {
                Entity entityInChildren = objectToReturn.GetComponentInChildren<Entity>(true);
                if (entityInChildren != null)
                    pooledEntity = entityInChildren;
            }

            if (pooledEntity != null)
            {
                pooledEntity.ClearAbnormalState();
                pooledEntity.ClearViewerRelation();
                EntityPawnAttachedSkillEffectCleanup.ClearForPawn(pooledEntity);
                EntityPawnStuckArrowCleanup.ClearForPawn(pooledEntity);
            }

            if (pooled != null)
            {
                // DeadManager fades via material instances — restore shared mats for next spawn.
                pooled.RestoreSharedMaterials();
            }

            // Reset while still active in the world hierarchy — _PoolSlot_* is inactive, so resetting
            // after SetParent(parent) would run on an inactive Animator (#2599).
            PooledNpcAnimatorLifecycle.ResetAnimatorsForPoolReturn(objectToReturn);
        }

        objectToReturn.transform.SetParent(parent);
        ResetPosition(objectToReturn);
        objectToReturn.SetActive(false);
        return true;
    }

    private bool HandlePoolReturn(ObjectType tag, GameObject prefab, GameObject objectToReturn, int maxSize)
    {
        Queue<GameObject> objectPool = poolDictionary[tag][prefab];
        int currentLimit = objectTypePoolLimits[tag];

        if (objectPool.Count >= currentLimit)
        {
            // Debug.LogWarning(
                // $"[ObjectPool] Return DROP(destroy) {tag}/{objectToReturn.name} " +
                // $"queueFull={objectPool.Count}/{currentLimit}");
            Minus1Create(prefab);
            FineageObjectDestroy.Destroy(objectToReturn);
        }
        else
        {
            objectPool.Enqueue(objectToReturn);
            // Debug.Log(
                // $"[ObjectPool] Return OK {tag}/{prefab.name} " +
                // $"queue={objectPool.Count}/{currentLimit}");
        }

        return true;
    }
}
