using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Production <see cref="ISkillVisualDirector"/>: skill catalog VFX for one cast session, fail-soft on missing assets,
/// and projectile teardown on cancel/end.
/// </summary>
public sealed class SkillCastProductionVisualDirector : ISkillVisualDirector
{
    static readonly Dictionary<ulong, SkillCastVisualHandle> LiveByGeneration =
        new Dictionary<ulong, SkillCastVisualHandle>();

    readonly MagicSkillUseDto _magic;
    readonly AnimationCombo _phaseCombo;
    readonly SkillExecutionPlan _plan;

    public SkillCastProductionVisualDirector(
        MagicSkillUseDto magic,
        AnimationCombo phaseCombo,
        SkillExecutionPlan plan)
    {
        _magic = magic;
        _phaseCombo = phaseCombo;
        _plan = plan;
    }

    public void BeginCast(SkillCastSession session)
    {
        if (session == null || _plan == null || _plan.Phases.Count == 0 || _magic == null)
            return;

        Entity entity = EntityActionSkill.ResolveEntity(session.CastId.CasterObjectId);
        if (entity == null)
            return;

        Skillgrp skill = _magic.SkillGrp;
        if (skill == null && TablePacketServices.SkillGrps != null)
            skill = TablePacketServices.SkillGrps.GetSkill(_magic.SkillId, _magic.SkillLvl);
        if (skill == null)
        {
            Debug.LogError(
                "[SkillVisualDirector] skillId=" + _magic.SkillId + " level=" + _magic.SkillLvl +
                " has no skillgrp row; skipping cast visuals");
            return;
        }

        MagicCastData cast = entity.GetMagicCastData();
        var handle = new SkillCastVisualHandle(session.CastId);
        handle.VisualRoot = SkillVisualEffectDispatch.PlayFromSkillReturning(entity, skill, cast);
        LiveByGeneration[session.CastId.Generation] = handle;
    }

    public void DetachAnimation(in SkillCastId castId)
    {
        if (!LiveByGeneration.TryGetValue(castId.Generation, out SkillCastVisualHandle handle) || handle == null)
            return;
        handle.StopCasterEmission();
    }

    public void EndCast(in SkillCastId castId)
    {
        if (!LiveByGeneration.TryGetValue(castId.Generation, out SkillCastVisualHandle handle) || handle == null)
            return;

        LiveByGeneration.Remove(castId.Generation);
        handle.Teardown();

        IProjectileManager projectiles = ProjectilePacketServices.Projectiles;
        projectiles?.StopAllProjectilesForAttacker(castId.CasterObjectId);
    }

    sealed class SkillCastVisualHandle
    {
        public readonly SkillCastId CastId;
        public GameObject VisualRoot;

        public SkillCastVisualHandle(SkillCastId castId) => CastId = castId;

        public void StopCasterEmission()
        {
            if (VisualRoot == null)
                return;

            CompositeProjectileLaunchHelper.SetPartVisualsVisible(VisualRoot.transform, false);
        }

        public void Teardown()
        {
            if (VisualRoot != null)
                Object.Destroy(VisualRoot);
            VisualRoot = null;
        }
    }
}