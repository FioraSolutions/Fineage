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

        objectToReturn.transform.SetParent(parent);
        ResetPosition(objectToReturn);

        PooledInstance pooled = objectToReturn.GetComponent<PooledInstance>();
        if (pooled != null &&
            (tag == ObjectType.Npc || tag == ObjectType.Monster || tag == ObjectType.User))
        {
            // DeadManager fades via material instances — restore shared mats for next spawn.
            pooled.RestoreSharedMaterials();
            ResetAnimatorsForPool(objectToReturn);
        }

        objectToReturn.SetActive(false);
        return true;
    }

    /// <summary>
    /// [agent 1] A dead monster is pooled while its Animator sits in the held Death state (speed 0, last frame). The
    /// respawn reused that Animator: the Death behaviour kept running on the LIVING entity and set DeathPoseHeld, so its
    /// real death later skipped its clip. Back to the controller's default state, speed 1, before the object sleeps.
    /// </summary>
    static void ResetAnimatorsForPool(GameObject pooledObject)
    {
        Animator[] animators = pooledObject.GetComponentsInChildren<Animator>(true);
        for (int i = 0; i < animators.Length; i++)
        {
            Animator animator = animators[i];
            if (animator == null || animator.runtimeAnimatorController == null)
                continue;
            AnimPlayback.RestoreAnimatorSpeed(animator);
            animator.Rebind();
            animator.Update(0f);
        }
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
            Destroy(objectToReturn);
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
