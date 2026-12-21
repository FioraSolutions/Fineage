using System;

/// <summary>
/// Classified target for <see cref="TargetWindow"/> layout. Distinct from raw <see cref="EntityType"/>.
/// </summary>
public enum TargetKind
{
    None,
    Self,
    Player,
    Npc,
    Mob,
    Summon,
}

/// <summary>
/// Resolves <see cref="TargetKind"/> from spawn / identity data (Mobius + client tables).
/// </summary>
public static class TargetKindResolver
{
    /// <summary>Tests and headless EditMode replace this; production reads <see cref="DomainPacketServices.LocalPlayer"/>.</summary>
    public static Func<int> ResolveLocalPlayerObjectId = DefaultLocalPlayerObjectId;

    static int DefaultLocalPlayerObjectId()
    {
        if (DomainPacketServices.LocalPlayer?.Identity == null)
            return 0;
        return DomainPacketServices.LocalPlayer.Identity.Id;
    }

    public static TargetKind Resolve(EntityIdentity identity)
    {
        if (identity == null)
            return TargetKind.None;

        int localId = ResolveLocalPlayerObjectId();
        if (localId > 0 && identity.Id == localId)
            return TargetKind.Self;

        if (identity.EntityType == EntityType.Player || identity.EntityType == EntityType.User)
            return TargetKind.Player;

        if (PetVisuals.IsPet(identity.Owned, identity.SummonState, identity.NpcId))
            return TargetKind.Summon;

        if (identity.EntityType == EntityType.Monster)
            return TargetKind.Mob;

        if (identity.EntityType == EntityType.NPC)
            return TargetKind.Npc;

        UnityEngine.Debug.LogError(
            "[TargetKindResolver] Unmapped EntityType " + identity.EntityType +
            " for objectId=" + identity.Id + " npcId=" + identity.NpcId + "; treating as Npc.");
        return TargetKind.Npc;
    }
}