using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Wire <c>SocialAction</c> vs locomotion (#2501).
/// Mobius CT0 does not broadcast social while the creature is translating
/// (see Fineage-Backend#1377 / <c>Creature.broadcastSocialAction</c>). The client still
/// arbitrates packet/animation races: at most one deferred wire action id per object id,
/// replayed when the bound move roster reports the pawn is no longer translating.
/// </summary>
public static class SocialActionLocomotionArbitration
{
    static readonly Dictionary<int, int> PendingWireActionByObjectId = new Dictionary<int, int>();

    public static void DeferWhileTranslating(Entity entity, int actionId)
    {
        if (entity?.Identity == null)
            return;
        int id = entity.Identity.Id;
        PendingWireActionByObjectId[id] = actionId;
        MagicGaitTrace.Event(entity, "PlaySocial-defer", "actionId=" + actionId + " reason=locomotion");
    }

    public static void FlushDeferred(Entity entity)
    {
        if (entity?.Identity == null)
            return;
        if (EntityActionVisual.IsEntityTranslating(entity))
            return;

        int id = entity.Identity.Id;
        int actionId;
        if (!PendingWireActionByObjectId.TryGetValue(id, out actionId))
            return;

        PendingWireActionByObjectId.Remove(id);
        MagicGaitTrace.Event(entity, "PlaySocial-flush", "actionId=" + actionId);
        EntityActionVisual.PlaySocial(entity, actionId);
    }

    public static void Forget(int objectId)
    {
        if (objectId != 0)
            PendingWireActionByObjectId.Remove(objectId);
    }
}