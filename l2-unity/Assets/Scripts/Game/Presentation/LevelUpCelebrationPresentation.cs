using System;
using UnityEngine;

/// <summary>
/// Interlude level-up pillar/glow (e_u004_a), levelup.ogg, and optional social gesture — shared by
/// level-up, class change, and subclass celebration packets.
/// </summary>
public static class LevelUpCelebrationPresentation
{
    public static bool TryPlay(Entity entity, InterludePresentationKind kind, string triggerLabel)
    {
        if (kind != InterludePresentationKind.LevelUpCelebration)
            return false;

        if (entity == null)
            throw new ArgumentNullException(nameof(entity), "[LevelUpCelebration] no entity trigger=" + triggerLabel);

        EventBus bus = ControllerPacketServices.Bus;
        if (bus == null)
            throw new InvalidOperationException(
                "[LevelUpCelebration] EventBus null trigger=" + triggerLabel + " entity=" + entity.name);

        int objectId = entity.Identity != null ? entity.Identity.Id : 0;
        bus.LevelUp(entity, objectId);
        return true;
    }
}