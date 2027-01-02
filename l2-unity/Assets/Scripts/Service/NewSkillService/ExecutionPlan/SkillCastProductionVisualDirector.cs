using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Production <see cref="ISkillVisualDirector"/>: skill catalog VFX for one cast session, fail-soft on missing assets,
/// and projectile teardown on cancel/end.
/// </summary>
public sealed class SkillCastProductionVisualDirector : ISkillVisualDirector
{
    static readonly Dictionary<SkillCastId, SkillCastVisualHandle> LiveByCastId =
        new Dictionary<SkillCastId, SkillCastVisualHandle>();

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
        if (session == null || _plan == null || _magic == null)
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
            handle.VisualRoot = SkillVisualEffectDispatch.PlayFromSkillReturning(entity, skill, cast, session.CastId);
            handle.ServerHitSeconds = cast != null ? Mathf.Max(0f, cast.HitTime) : 0f;
            handle.PresentationLifeSeconds = ResolvePresentationLifeSeconds(cast, skill);
        }
        catch (System.Exception ex)
        {
            Debug.LogError(
                "[SkillVisualDirector] skillId=" + skill.Id + " level=" + skill.Level +
                " cast visuals failed soft: " + ex.Message);
            handle.VisualRoot = null;
            handle.PresentationLifeSeconds = 0f;
        }
        finally
        {
            SkillCastVisualTag.EndStarting();
        }
        if (handle.VisualRoot != null)
            SkillCastVisualTag.StampTree(handle.VisualRoot, session.CastId.CasterObjectId, session.CastId.Generation);
        LiveByCastId[session.CastId] = handle;
    }

    public void DetachAnimation(in SkillCastId castId)
    {
        // Cast VFX lifetime is emission-window driven (#3052). Do not hide or stop cast emitters at animation
        // detach; song/dance fixed-duration and caster-attached shot VFX outlive the stance (#2746, #3057).
        // Channel / movement release stays at server hit (#2827, #3044).
        _ = castId;
    }

    public void EndCast(in SkillCastId castId, SkillCastEndReason reason)
    {
        if (reason == SkillCastEndReason.CasterDied || reason == SkillCastEndReason.Despawned)
        {
            Entity caster = EntityActionSkill.ResolveEntity(castId.CasterObjectId);
            SkillCastCasterVisualCleanup.EndDetachedCastPresentationForCaster(
                castId.CasterObjectId,
                caster != null ? caster.transform : null);
        }

        if (!TryGetHandle(castId, out SkillCastVisualHandle handle))
            return;

        LiveByCastId.Remove(castId);
        SkillCastEndLedger.CastEndRecord record =
            SkillCastEndLedger.ForPipelineCast(castId.CasterObjectId, castId.Generation);
        bool hitHappened = record != null && record.HasReleased;
        bool suppressPending = record != null && record.SuppressPendingParts;

        if (reason == SkillCastEndReason.CasterDied || reason == SkillCastEndReason.Despawned)
        {
            if (suppressPending)
                handle.DiscardPendingParts();
            ClearCastTaggedForCast(castId);
            handle.AbortVisual();
            return;
        }

        if (ShouldAbortBeforeHit(reason, hitHappened))
        {
            if (suppressPending || SkillCastEndLedger.SuppressPendingPartsFor(castId.CasterObjectId, castId.Generation))
                handle.DiscardPendingParts();
            ClearCastTaggedForCast(castId);
            handle.AbortVisual();
            return;
        }

        if (hitHappened)
            handle.FlushPendingShootPartsAtCastRelease();

        if (handle.TryReleaseVisualToOutlive())
            return;

        ClearCastTaggedForCast(castId);
        handle.Teardown();
    }

    static void ClearCastTaggedForCast(in SkillCastId castId)
    {
        Entity caster = EntityActionSkill.ResolveEntity(castId.CasterObjectId);
        if (caster == null)
            return;
        EntityPawnAttachedSkillEffectCleanup.ClearCastTaggedUnderPawn(
            caster.transform, castId.CasterObjectId, castId.Generation);
    }

    static bool ShouldAbortBeforeHit(SkillCastEndReason reason, bool hitHappened)
    {
        if (hitHappened)
            return false;

        switch (reason)
        {
            case SkillCastEndReason.Completed:
                return false;
            case SkillCastEndReason.Cancelled:
            case SkillCastEndReason.Interrupted:
            case SkillCastEndReason.Superseded:
                return true;
            default:
                return true;
        }
    }

    static float ResolvePresentationLifeSeconds(MagicCastData cast, Skillgrp skill)
    {
        if (cast == null || skill == null || cast.HitTime <= 0f)
        {
            return 0f;
        }

        SkillVisualCatalog catalog = SkillVisualRuntime.Catalog();
        SkillVisualResolution resolution = SkillVisualEffectDispatch.ResolveForCast(catalog, skill.Id, skill.Level);
        return SkillVisualPlayback.ResolveCastPresentationLifeSeconds(cast.HitTime, resolution);
    }

    static bool TryGetHandle(in SkillCastId castId, out SkillCastVisualHandle handle)
    {
        if (!LiveByCastId.TryGetValue(castId, out handle) || handle == null)
            return false;
        if (handle.CastId != castId)
        {
            handle = null;
            return false;
        }
        return true;
    }

    sealed class SkillCastVisualHandle
    {
        public readonly SkillCastId CastId;
        public GameObject VisualRoot;
        public float ServerHitSeconds;
        public float PresentationLifeSeconds;

        public SkillCastVisualHandle(SkillCastId castId) => CastId = castId;

        public bool TryReleaseVisualToOutlive()
        {
            if (VisualRoot == null || PresentationLifeSeconds <= 0f)
            {
                return false;
            }

            if (!CastEmitterPlaybackWindow.PresentationExtendsPastServerHit(
                    ServerHitSeconds,
                    PresentationLifeSeconds))
            {
                return false;
            }

            float remaining = Mathf.Max(0.01f, PresentationLifeSeconds - ServerHitSeconds);
            ParticleEmitterV2.SetVisible(VisualRoot.transform, true);
            SkillCastVisualOutlive.AttachIfNeeded(VisualRoot, remaining, CastId.CasterObjectId);
            VisualRoot = null;
            return true;
        }

        public void AbortVisual()
        {
            if (VisualRoot == null)
                return;

            ParticleEmitterV2.StopAll(VisualRoot.transform);
            Teardown();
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

        /// <summary>
        /// Spawn pending OnAnimationShoot / server-release shot parts before the cast visual root is torn down.
        /// Creature casts with MobSkillAnimgrp cosmetic clips never reach AnimationShoot on the unified composite (#3002).
        /// </summary>
        public void FlushPendingShootPartsAtCastRelease()
        {
            if (VisualRoot == null)
                return;

            CompositeEffectV2[] composites = VisualRoot.GetComponentsInChildren<CompositeEffectV2>(true);
            for (int i = 0; i < composites.Length; i++)
            {
                CompositeEffectV2 composite = composites[i];
                if (composite != null && composite.isActiveAndEnabled)
                    composite.ForceShootNow("cast-visual-release");
            }
        }

        public void Teardown()
        {
            if (VisualRoot == null)
                return;
            GameObject root = VisualRoot;
            VisualRoot = null;
            FineageObjectDestroy.Destroy(root);
        }
    }
}