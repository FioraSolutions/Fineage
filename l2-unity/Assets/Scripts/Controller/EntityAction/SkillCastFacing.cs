using UnityEngine;

/// <summary>
/// One entry for turning a caster toward its skill target at cast start (#2567). Mobius
/// <c>Creature.doCast</c> / <c>beginCast</c>: <c>if (target != this) setHeading(calculateHeadingFrom(this, target))</c>
/// and magic / bow casts keep updating heading until the shot.
/// </summary>
public static class SkillCastFacing
{
    /// <summary>
    /// Registers facing for a <see cref="MagicSkillUseDto"/> cast. Self-cast and skills with no
    /// resolvable target clear any prior follow; targeted casts use live follow (magic, bow, or any
    /// cast with a server hit time) or a single swing turn for instant physical skills.
    /// </summary>
    public static void Apply(Entity caster, MagicSkillUseDto magic, Entity resolvedTarget = null)
    {
        if (caster == null || caster.Identity == null || magic == null)
            return;

        int objectId = caster.Identity.Id;
        Entity target = resolvedTarget ?? ResolveTarget(caster, magic);
        bool selfCast = IsSelfCast(caster, magic, target);

        if (selfCast || target == null)
        {
            CombatPacketServices.Facing?.EndFollow(objectId, "skill-self-or-no-target");
            return;
        }

        Transform actor = caster.transform;
        Transform targetTf = target.transform;
        if (actor == null || targetTf == null || actor == targetTf)
        {
            CombatPacketServices.Facing?.EndFollow(objectId, "skill-self-or-no-target");
            return;
        }

        if (NeedsFollowDuringCast(caster, magic))
        {
            int rate = SkillExecutionPlanResolver.PlayerCastKindOf(magic) == SkillPlanKind.Magic
                ? L2PawnYaw.MagicRotationRateYaw
                : L2PawnYaw.RotationRateYaw;
            CombatPacketServices.EnsureFacing().BeginFollow(objectId, actor, targetTf, rate);
            return;
        }

        CombatPacketServices.EnsureFacing().TurnOnce(objectId, actor, targetTf);
    }

    /// <summary>Local hero path: intention Enter has no pre-resolved entity.</summary>
    public static void ApplyLocalHero(PlayerEntity player, MagicSkillUseDto magic)
    {
        if (player == null || magic == null)
            return;
        Apply(player, magic, ResolveTarget(player, magic));
    }

    /// <summary>
    /// True when the cast should keep facing the target until the action ends (shot / state exit),
    /// not only snap once at swing start.
    /// </summary>
    public static bool NeedsFollowDuringCast(Entity caster, MagicSkillUseDto magic)
    {
        if (magic == null || caster == null)
            return false;
        if (SkillExecutionPlanResolver.PlayerCastKindOf(magic) == SkillPlanKind.Magic)
            return true;
        if (CombatFacingService.IsUsingBow(caster))
            return true;
        // PHYS Mix / SpAtk with a server wind-up (Sonic Blaster Mix06, …): keep aligned through hitTime.
        return magic.HitTime > 0;
    }

    public static bool IsSelfCast(Entity caster, MagicSkillUseDto magic, Entity resolvedTarget)
    {
        // Same rules as SkillCastSound.IsSelfCastTarget: packet names the caster, or the resolved pawn is the caster.
        // An unresolved target (null) is not self-cast when TargetId names another object.
        if (magic == null)
            return true;
        if (caster == null)
            return false;
        if (caster.Identity != null && magic.TargetId > 0 && magic.TargetId == caster.Identity.Id)
            return true;
        return resolvedTarget != null && ReferenceEquals(resolvedTarget, caster);
    }

    /// <summary>
    /// The skill target transform for facing, shared with <see cref="SkillCastSound"/> resolution:
    /// packet object id, then the caster's attack / UI target when the world registry is not ready yet.
    /// </summary>
    public static Entity ResolveTarget(Entity caster, MagicSkillUseDto magic)
    {
        if (caster == null || magic == null)
            return null;

        int targetId = magic.TargetId;
        if (caster.Identity != null && targetId > 0 && targetId == caster.Identity.Id)
            return null;

        if (targetId > 0)
        {
            Entity fromWorld = LookupWorldEntity(targetId);
            if (fromWorld != null && fromWorld != caster)
                return fromWorld;
            Entity fromSelected = FindSelectedTarget(caster, targetId);
            if (fromSelected != null && fromSelected != caster)
                return fromSelected;
        }

        return null;
    }

    static Entity LookupWorldEntity(int objectId)
    {
        World world = ControllerPacketServices.GameWorld
                      ?? WorldApplyPacketServices.GameWorld
                      ?? GamePacketServices.GameWorld;
        return world != null ? world.GetEntityNoLockSync(objectId) : null;
    }

    static Entity FindSelectedTarget(Entity caster, int targetId)
    {
        if (caster.AttackTarget != null)
        {
            Entity attack = caster.AttackTarget.GetComponent<Entity>();
            if (attack != null && attack.Identity != null && attack.Identity.Id == targetId)
                return attack;
        }

        if (caster.Target != null)
        {
            Entity uiTarget = caster.Target.GetComponent<Entity>();
            if (uiTarget != null && uiTarget.Identity != null && uiTarget.Identity.Id == targetId)
                return uiTarget;
        }

        return null;
    }
}