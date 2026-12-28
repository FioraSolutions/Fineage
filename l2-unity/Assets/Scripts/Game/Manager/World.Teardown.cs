using System;
using System.Collections.Generic;
using UnityEngine;

public partial class World
{
    /// <summary>
    /// Removes every spawned entity for session end. Map door meshes in the scene are untouched; only live door proxies despawn.
    /// </summary>
    public void TeardownActiveWorldEntities(string reason)
    {
        CancelPendingNpcSpawns();

        if (_entities == null)
        {
            SpawnFrameBudget.ClearAllCancelled();
            return;
        }

        if (_deadManager is DeadManager deadManager)
            deadManager.HaltCorpseTimersForWorldTeardown();

        var objectIds = new List<int>(_entities.AllCount);
        _entities.CollectAllIds(objectIds);

        try
        {
            for (int i = 0; i < objectIds.Count; i++)
            {
                int objectId = objectIds[i];
                try
                {
                    TeardownEntityForSessionEnd(objectId, reason);
                }
                catch (Exception ex)
                {
                    Debug.LogError(
                        "[World] TeardownActiveWorldEntities failed objectId="
                        + objectId
                        + " reason="
                        + reason
                        + ": "
                        + ex);
                }
            }

            CancelPendingEntityWaits();
        }
        finally
        {
            _entities.Clear();
            SpawnFrameBudget.ClearAllCancelled();
        }
    }

    void TeardownEntityForSessionEnd(int objectId, string reason)
    {
        if (!_entities.TryGet(objectId, out Entity entity))
            return;

        bool destroyedBody = entity == null || (entity as UnityEngine.Object) == null;
        if (destroyedBody)
        {
            LogInactiveRegisteredBodyIfNeeded(objectId, entity, reason);
            CleanupEntitySessionStateById(objectId, entity);
            return;
        }

        LogInactiveRegisteredBodyIfNeeded(objectId, entity, reason);

        if (entity is PlayerEntity player && player.Identity != null && player.Identity.Owned)
        {
            if (_localPlayer != null && _localPlayer.IsLocalId(objectId))
            {
                CleanupEntitySessionStateById(objectId, entity);
                return;
            }
        }

        if (entity is ItemEntity && _itemDropPresentation != null)
            _itemDropPresentation.StopItemPresentation(objectId);

        try
        {
            RemoveObject(objectId);
        }
        catch (Exception ex)
        {
            Debug.LogError(
                "[World] TeardownActiveWorldEntities failed objectId="
                + objectId
                + " reason="
                + reason
                + " during RemoveObject: "
                + ex);
            CleanupEntitySessionStateById(objectId, entity);
            DestroyTeardownOrphanBody(entity);
        }
    }

    static void DestroyTeardownOrphanBody(Entity entity)
    {
        if (entity == null)
            return;

        GameObject body = entity.gameObject;
        if (body == null)
            return;

#if UNITY_EDITOR
        if (!Application.isPlaying)
            UnityEngine.Object.DestroyImmediate(body);
        else
#endif
            UnityEngine.Object.Destroy(body);
    }

    void CleanupEntitySessionStateById(int objectId, Entity entity)
    {
        CancelPendingNpcSpawn(objectId);
        if (_npcDeco != null)
            _npcDeco.Stop(objectId);
        if (_appearFade != null)
            _appearFade.Cancel(objectId);

        if (entity != null && entity.transform != null)
            L2ActorPointLights.UnregisterActorRoot(entity.transform);

        if (_visibility != null)
            _visibility.Unregister(objectId);
        if (_moveRoster != null)
            _moveRoster.Forget(objectId);
        EntitySpawnShared.ForgetUserGround(objectId);
        _entities.Unregister(objectId);
        _entityWait.Fail(objectId);
        if (_entityActions != null && !ReferenceEquals(entity, null))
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
        if (entity != null && (entity as UnityEngine.Object) != null)
            return;

        string typeName = entity != null ? entity.GetType().Name : "null";
        Debug.LogError(
            "[World] destroyed body still registered objectId="
            + objectId
            + " type="
            + typeName
            + " reason="
            + reason);
    }
}