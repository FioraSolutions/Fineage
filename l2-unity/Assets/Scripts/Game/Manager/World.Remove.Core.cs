using System;
using System.Security.Principal;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.UIElements.Experimental;
using System.Collections.Generic;
using System.Threading.Tasks;
using VContainer;

public partial class World
{
    public void RemoveObject(int id) {
        Entity entity;
        if (!_entities.TryGet(id, out entity))
        {
            // Debug.LogWarning($"[DeleteObject] RemoveObject MISS dict id={id} (already gone or never spawned)");
            return;
        }

        string goName = entity != null ? entity.name : "null";
        string typeName = entity != null ? entity.GetType().Name : "null";
        if (CombatTrace.Enabled)
            CombatTrace.Write("obj.remove", "id=" + id + " type=" + typeName + " dead=" + (entity != null && entity.IsDead()));
        if (entity != null && entity.Identity != null && entity.Identity.Id > 0)
        {
            SkillCastCasterVisualCleanup.EndDetachedCastPresentationForCaster(
                entity.Identity.Id,
                entity.transform);
        }

        GameObject go = entity != null ? entity.gameObject : null;
        bool wasActive = go != null && go.activeSelf;
        string parentBefore = go != null && go.transform.parent != null
            ? go.transform.parent.name
            : "null";

        // Debug.Log(
            // $"[DeleteObject] RemoveObject START id={id} type={typeName} name={goName} " +
            // $"activeSelf={wasActive} parent={parentBefore}");

        if (_npcDeco != null)
            _npcDeco.Stop(id);

        EntityWeaponChargeState.ClearCharges(entity);
        EntityPawnAttachedSkillEffectCleanup.ClearForPawn(entity);
        EntityPawnStuckArrowCleanup.ClearForPawn(entity);
        UnregisterObject(id, entity);
        if (_appearFade != null)
            _appearFade.Cancel(id);

        if (go == null)
        {
            // Debug.LogWarning($"[DeleteObject] RemoveObject id={id} entity.gameObject is null");
            return;
        }

        // City NPC + field monsters + remote users → pool. If pool fails or leaves object visible → Destroy.
        if (_objectPool != null &&
            (entity is NpcEntity || entity is MonsterEntity || entity is UserEntity) &&
            !(entity is ItemEntity))
        {
            ObjectType poolType = entity is MonsterEntity
                ? ObjectType.Monster
                : entity is UserEntity
                    ? ObjectType.User
                    : ObjectType.Npc;
            bool returned = _objectPool.ReturnToPool(poolType, go);
            bool stillVisible = go != null && go.activeInHierarchy;
            // Debug.Log(
                // $"[DeleteObject] RemoveObject {poolType} id={id} returned={returned} " +
                // $"activeSelf={(go != null && go.activeSelf)} " +
                // $"activeInHierarchy={stillVisible} " +
                // $"parent={(go != null && go.transform.parent != null ? go.transform.parent.name : "null")}");

            if (returned && !stillVisible)
            {
                return;
            }

            // Debug.LogWarning(
                // $"[DeleteObject] RemoveObject {poolType} id={id} pool did not hide → Destroy " +
                // $"(returned={returned} stillVisible={stillVisible})");
        }

        DestroyEntityBodyGameObject(go);
        // Debug.Log($"[DeleteObject] RemoveObject DESTROY id={id} name={goName}");
    }

    static void DestroyEntityBodyGameObject(GameObject go) => FineageObjectDestroy.Destroy(go);

    void UnregisterObject(int id, Entity entity)
    {
        if (entity != null && entity.transform != null)
            L2ActorPointLights.UnregisterActorRoot(entity.transform);

        _visibility.Unregister(id);

        _moveRoster.Forget(id);
        StriderRideService ride = AnimationPacketServices.StriderRide;
        if (ride != null)
            ride.ForgetRider(id);
        EntitySpawnShared.ForgetUserGround(id);
        _entities.Unregister(id);
        _entityWait.Fail(id);
        _entityActions.Remove(entity);

        if (_gravityNpc != null)
            _gravityNpc.DeleteGravity(id);

        if (_animationHandles.TryGetValue(id, out EntityHandle animationHandle))
        {
            _animationHandles.Remove(id);
            _animationRoster.UnregisterController(animationHandle);
        }
        else
        {
            // A pawn that never got an animation controller (or lost it) can still own the cast lease: the roster retires it through
            // the same BaseAnimationManager.RetirePawn release as UnregisterController, so World has no release of its own.
            _animationRoster.RetireUnanimated(id);
        }
    }

    void BeginActorDisappear(int id, Entity entity, Action<GameObject> onFinished)
    {
        if (entity != null && entity.Identity != null && entity.Identity.Id > 0)
        {
            SkillCastCasterVisualCleanup.EndDetachedCastPresentationForCaster(entity.Identity.Id, entity.transform);
        }

        EntityActionVisual.CancelMove(entity);
        EntityActionVisual.PlayDisappearWait(entity);
        GameObject go = entity != null ? entity.gameObject : null;
        if (_npcDeco != null)
            _npcDeco.Stop(id);
        UnregisterObject(id, entity);
        _nameplates.Remove(id);
        SetEntityInteraction(go, false);

        if (_appearFade == null || go == null)
        {
            if (onFinished != null)
                onFinished(go);
            return;
        }

        _appearFade.BeginDisappear(entity, onFinished);
    }
}
