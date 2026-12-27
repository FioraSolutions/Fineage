using System.Collections.Generic;
using UnityEngine;

public partial class World
{
    /// <summary>
    /// Removes every spawned entity for session end. Map door meshes in the scene are untouched; only live door proxies despawn.
    /// </summary>
    public void TeardownActiveWorldEntities(string reason)
    {
        if (_entities == null)
            return;

        CancelPendingNpcSpawns();
        _worldApply?.CancelAllNpcSpawnRetries();

        if (_deadManager is DeadManager deadManager)
            deadManager.HaltCorpseTimersForWorldTeardown();

        var objectIds = new List<int>(_entities.AllCount);
        _entities.CollectAllIds(objectIds);

        for (int i = 0; i < objectIds.Count; i++)
            TeardownEntityForSessionEnd(objectIds[i], reason);

        CancelPendingEntityWaits();
        _entities.Clear();
    }

    void TeardownEntityForSessionEnd(int objectId, string reason)
    {
        if (!_entities.TryGet(objectId, out Entity entity))
            return;

        if (entity == null || (entity as Object) == null)
        {
            LogInactiveRegisteredBodyIfNeeded(objectId, entity, reason);
            _entities.Unregister(objectId);
            _entityWait.Fail(objectId);
            return;
        }

        LogInactiveRegisteredBodyIfNeeded(objectId, entity, reason);

        if (entity is PlayerEntity player && player.Identity != null && player.Identity.Owned)
        {
            if (_localPlayer != null && _localPlayer.IsLocalId(objectId))
            {
                UnregisterObjectForTeardown(objectId, entity);
                return;
            }
        }

        if (entity is ItemEntity && _itemDropPresentation != null)
            _itemDropPresentation.StopItemPresentation(objectId);

        RemoveObjectForTeardown(objectId, entity);
    }

    void RemoveObjectForTeardown(int objectId, Entity entity)
    {
        if (CanUseFullRemovePipeline())
        {
            RemoveObject(objectId);
            return;
        }

        CancelPendingNpcSpawn(objectId);
        if (_npcDeco != null)
            _npcDeco.Stop(objectId);
        if (_appearFade != null)
            _appearFade.Cancel(objectId);

        GameObject go = entity != null ? entity.gameObject : null;
        UnregisterObjectForTeardown(objectId, entity);
        if (go != null)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
                DestroyImmediate(go);
            else
                Destroy(go);
#else
            Destroy(go);
#endif
        }
    }

    bool CanUseFullRemovePipeline() =>
        _visibility != null && _entityActions != null && _moveRoster != null;

    void UnregisterObjectForTeardown(int objectId, Entity entity)
    {
        if (entity != null && entity.transform != null)
            L2ActorPointLights.UnregisterActorRoot(entity.transform);

        if (_visibility != null)
            _visibility.Unregister(objectId);
        if (_moveRoster != null)
            _moveRoster.Forget(objectId);
        EntitySpawnShared.ForgetUserGround(objectId);
        _entities.Unregister(objectId);
        _entityWait.Fail(objectId);
        if (_entityActions != null)
            _entityActions.Remove(entity);
        if (_gravityNpc != null)
            _gravityNpc.DeleteGravity(objectId);

        if (_animationHandles.TryGetValue(objectId, out EntityHandle animationHandle))
        {
            _animationHandles.Remove(objectId);
            if (_animationRoster != null)
                _animationRoster.UnregisterController(animationHandle);
        }
        else if (_animationRoster != null)
            _animationRoster.RetireUnanimated(objectId);
    }

    static void LogInactiveRegisteredBodyIfNeeded(int objectId, Entity entity, string reason)
    {
        bool inactive = entity == null
                        || (entity as Object) == null
                        || !entity.gameObject.activeInHierarchy;
        if (!inactive)
            return;

        string typeName = entity != null ? entity.GetType().Name : "null";
        Debug.LogError(
            "[World] inactive body still registered objectId="
            + objectId
            + " type="
            + typeName
            + " reason="
            + reason);
    }
}