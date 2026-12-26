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
        SkillCastVisualTag.BeginStarting(session.CastId.CasterObjectId, session.CastId.Generation);
        try
        {
            handle.VisualRoot = SkillVisualEffectDispatch.PlayFromSkillReturning(entity, skill, cast);
        }
        finally
        {
            SkillCastVisualTag.EndStarting();
        }
        // Projectiles launched from this visual carry this cast's id, so their impact reaches this cast (#2870 review).
        SkillCastVisualTag.StampTree(handle.VisualRoot, session.CastId.CasterObjectId, session.CastId.Generation);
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
        // Cancelled / interrupted / died / superseded / despawned BEFORE release: drop this cast's pending hit,
        // delayed and unlaunched shoot parts now, before Object.Destroy (end of frame) could flush-spawn them.
        // Projectiles already launched by this or an earlier cast are never touched (scoped by castId).
        if (SkillCastEndLedger.SuppressPendingPartsFor(castId.CasterObjectId, castId.Generation))
            handle.DiscardPendingParts();
        handle.Teardown();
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

        public void DiscardPendingParts()
        {
            if (VisualRoot == null)
                return;
            int cleared = 0;
            CompositeEffectV2[] composites = VisualRoot.GetComponentsInChildren<CompositeEffectV2>(true);
            for (int i = 0; i < composites.Length; i++)
            {
                if (composites[i] != null)
                    cleared += composites[i].DiscardPendingPartsOnCancel();
            }
            Debug.Log("[CastSync] VFX.cancel discard pending cast=" + CastId + " composites=" + composites.Length +
                      " cleared=" + cleared);
        }

        public void Teardown()
        {
            if (VisualRoot != null)
                Object.Destroy(VisualRoot);
            VisualRoot = null;
        }
    }
}