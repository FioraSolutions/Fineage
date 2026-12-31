using UnityEngine;

public partial class World
{
    void BeginDetachedCorpseFade(int objectId, Entity entity)
    {
        if (entity == null)
        {
            return;
        }

        if (_deadManager == null)
        {
            RemoveObject(objectId);
            return;
        }

        bool culled = objectId != 0
            && VisibilityTierRegistry.GetTier(objectId) == CrowdDetailTier.TCulled;

        if (entity.Identity != null && entity.Identity.Id > 0)
        {
            TargetManager targets = TargetPacketServices.Targets;
            targets?.TryClearTargetSilentlyIfMatches(objectId);
        }

        NameplatesManager nameplates = NameplatePacketServices.Nameplates;
        if (nameplates != null)
        {
            nameplates.Remove(objectId);
        }

        EntityWeaponChargeState.ClearCharges(entity);
        SetEntityInteraction(entity.gameObject, false);

        if (_npcDeco != null)
        {
            _npcDeco.Stop(objectId);
        }

        if (_appearFade != null)
        {
            _appearFade.Cancel(objectId);
        }

        UnregisterObject(objectId, entity);

        ObjectType poolType = entity is MonsterEntity
            ? ObjectType.Monster
            : ObjectType.Npc;

        var session = new CorpseFadeSession
        {
            Entity = entity,
            PoolType = poolType,
            FormerObjectId = objectId,
            WasVisibilityCulled = culled,
        };

        _deadManager.BeginDetachedCorpseFade(session);
    }

    void CompleteCorpseFadeVisual(DeadData data)
    {
        if (data == null)
        {
            return;
        }

        Entity entity = data.GetEntity();
        GameObject go = entity != null ? entity.gameObject : null;
        if (go == null)
        {
            return;
        }

        L2ActorFade fade = ManagerInteractionPacketServices.ActorFade;
        data.RestoreFadeMaterials(fade);

        SetEntityInteraction(go, true);

        if (_objectPool != null)
        {
            bool returned = _objectPool.ReturnToPool(data.PoolType, go);
            if (returned && !go.activeInHierarchy)
            {
                return;
            }
        }

        DestroyEntityBodyGameObject(go);
    }

    public void ClearFadingCorpsesImmediately()
    {
        if (_deadManager is DeadManager deadManager)
        {
            deadManager.ClearAllFadingCorpsesImmediately();
        }
    }
}