/// <summary>
/// Interaction SoT (#930): wire <c>Attackable</c> (via <see cref="NetNpcSession"/>) drives
/// cursor and click intent — not <c>is MonsterEntity</c> alone (Folk can reuse monster meshes).
/// </summary>
public static class EntityInteraction
{
    public enum CursorKind
    {
        Default,
        Attack,
        Talk,

        /// <summary>Ctrl held over a non-attackable entity (player, friendly NPC, pet) — force-attack dagger.</summary>
        ForceAttack,

        /// <summary>Ctrl held over an attackable entity — force-attack dagger, hostile variant.</summary>
        ForceAttackHostile
    }

    /// <summary>
    /// Hover / targeted cursor for a world entity.
    /// </summary>
    public static CursorKind ResolveCursor(Entity entity)
    {
        return ResolveCursor(entity, GameCtrl.IsHeld);
    }

    /// <summary>
    /// Hover / targeted cursor for a world entity. <paramref name="forceAttack"/> is Ctrl held: the
    /// Interlude force-use / force-attack modifier. It is the same input the click intent reads, so
    /// hover and click always agree on what Ctrl means.
    /// </summary>
    public static CursorKind ResolveCursor(Entity entity, bool forceAttack)
    {
        if (entity == null || entity.Identity == null)
            return CursorKind.Default;

        if (forceAttack)
            return IsAttackable(entity) ? CursorKind.ForceAttackHostile : CursorKind.ForceAttack;

        if (PetVisuals.IsPet(entity.Identity.Owned, entity.Identity.SummonState, entity.Identity.NpcId))
            return CursorKind.Talk;

        if (IsAttackable(entity))
            return CursorKind.Attack;

        if (entity is NpcEntity || entity is MonsterEntity || entity is NetworkEntity)
        {
            if (entity is PlayerEntity || entity is UserEntity)
                return CursorKind.Default;
            return CursorKind.Talk;
        }

        return CursorKind.Default;
    }

    /// <summary>
    /// Resolve for tests and callers that already know the attackable verdict under Ctrl, so the
    /// dagger choice is exercised without a live <see cref="NetNpcSession"/>.
    /// </summary>
    public static CursorKind ResolveCursorWithForceAttack(bool attackable)
    {
        return attackable ? CursorKind.ForceAttackHostile : CursorKind.ForceAttack;
    }

    /// <summary>
    /// True when a non-force click should swing instead of talk.
    /// </summary>
    public static bool IsAttackable(Entity entity)
    {
        if (entity == null || entity.Identity == null)
            return false;

        return NetNpcSession.IsAttackable(
            entity.Identity.Id,
            entity is MonsterEntity);
    }

    /// <summary>
    /// True when a peaceful network NPC should open talk (not attack) on click.
    /// </summary>
    public static bool ShouldTalkOnClick(Entity entity, bool forceAttack)
    {
        if (forceAttack || entity == null)
            return false;
        if (entity is PlayerEntity || entity is UserEntity || entity is ItemEntity)
            return false;
        if (entity.Identity != null && NetDoorSession.IsLiveDoorObject(entity.Identity.Id))
            return false;
        if (!(entity is NetworkEntity))
            return false;
        return !IsAttackable(entity);
    }

    /// <summary>
    /// True when a second click on the selected target should send <c>AttackRequest</c> so the zone can open/close
    /// an operable door (Mobius <c>RequestAction</c> on <c>DoorInstance</c>, #3596).
    /// </summary>
    public static bool ShouldSendDoorInteractOnClick(Entity entity, bool forceAttack)
    {
        if (forceAttack || entity?.Identity == null)
            return false;
        return NetDoorSession.IsLiveDoorObject(entity.Identity.Id);
    }
}
