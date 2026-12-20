using UnityEngine;

/// <summary>
/// Production <see cref="ISkillFacingDriver"/>: turns the caster toward the snapshot target at cast start without re-reading
/// live UI selection.
/// </summary>
public sealed class SkillCastProductionFacing : ISkillFacingDriver
{
    readonly MagicSkillUseDto _magic;

    public SkillCastProductionFacing(MagicSkillUseDto magic)
    {
        _magic = magic;
    }

    public void BeginCast(in SkillCastSnapshot snapshot)
    {
        if (_magic == null)
            return;

        Entity caster = EntityActionSkill.ResolveEntity(snapshot.CastId.CasterObjectId);
        if (caster == null)
            return;

        Entity target = ResolveTargetFromSnapshot(caster, snapshot);
        if (target == null && snapshot.Target.Kind == SkillTargetKind.Entity && snapshot.Target.TargetObjectId > 0)
        {
            int targetId = snapshot.Target.TargetObjectId;
            if (ControllerPacketServices.GameWorld != null)
                target = ControllerPacketServices.GameWorld.GetEntityNoLockSync(targetId);
        }

        SkillCastFacing.Apply(caster, _magic, target);
    }

    public void EndCast(in SkillCastId castId)
    {
        CombatPacketServices.Facing?.EndFollow(castId.CasterObjectId, "skill-cast-session-end");
    }

    static Entity ResolveTargetFromSnapshot(Entity caster, SkillCastSnapshot snapshot)
    {
        if (snapshot.IsSelfTarget || snapshot.Target.Kind == SkillTargetKind.None)
            return null;
        if (snapshot.Target.Kind != SkillTargetKind.Entity)
            return null;

        int targetId = snapshot.Target.TargetObjectId;
        if (targetId <= 0 || caster.Identity != null && targetId == caster.Identity.Id)
            return null;

        World world = ControllerPacketServices.GameWorld
                      ?? WorldApplyPacketServices.GameWorld
                      ?? GamePacketServices.GameWorld;
        return world != null ? world.GetEntityNoLockSync(targetId) : null;
    }
}