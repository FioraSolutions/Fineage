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
            handle.VisualRoot = SkillVisualEffectDispatch.PlayFromSkillReturning(entity, skill, cast);
            handle.ServerHitSeconds = cast != null ? Mathf.Max(0f, cast.HitTime) : 0f;
            handle.PresentationLifeSeconds = ResolvePresentationLifeSeconds(cast, skill);
        }
        finally
        {
            SkillCastVisualTag.EndStarting();
        }
        SkillCastVisualTag.StampTree(handle.VisualRoot, session.CastId.CasterObjectId, session.CastId.Generation);
        LiveByCastId[session.CastId] = handle;
    }

    public void DetachAnimation(in SkillCastId castId)
    {
        // Cast VFX lifetime is emission-window driven (#3052). Do not hide cast emitters at animation detach;
        // channel / movement release stays at server hit (#2827, #3044).
        if (!TryGetHandle(castId, out SkillCastVisualHandle handle))
            return;
        handle.StopCasterEmission();
    }

    public void EndCast(in SkillCastId castId, SkillCastEndReason reason)
    {
        if (!TryGetHandle(castId, out SkillCastVisualHandle handle))
            return;

        LiveByCastId.Remove(castId);
        SkillCastEndLedger.CastEndRecord record =
            SkillCastEndLedger.ForPipelineCast(castId.CasterObjectId, castId.Generation);
        bool hitHappened = record != null && record.HasReleased;
        bool suppressPending = record != null && record.SuppressPendingParts;

        if (reason == SkillCastEndReason.CasterDied || reason == SkillCastEndReason.Despawned)
        {
            SkillCastVisualOutlive.EndForCaster(castId.CasterObjectId);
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

        handle.DrainEmissionKeepParticles();
        if (handle.TryReleaseVisualToOutlive(reason, hitHappened))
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
        SkillVisualResolution resolution = catalog.Resolve(
            skill.Id,
            skill.Level,
            assetKey =>
            {
                BaseEffect prefab;
                string path;
                return SkillVisualRuntime.TryLoadPrefab(assetKey, out prefab, out path);
            });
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

        public bool TryReleaseVisualToOutlive(SkillCastEndReason reason, bool hitHappened)
        {
            if (VisualRoot == null || PresentationLifeSeconds <= 0f)
            {
                return false;
            }

            if (!ShouldOutliveAfterEnd(reason, hitHappened))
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

        static bool ShouldOutliveAfterEnd(SkillCastEndReason reason, bool hitHappened)
        {
            switch (reason)
            {
                case SkillCastEndReason.Completed:
                    return true;
                case SkillCastEndReason.Superseded:
                    return hitHappened;
                case SkillCastEndReason.Interrupted:
                    return hitHappened;
                default:
                    return false;
            }
        }

        public void DrainEmissionKeepParticles()
        {
            if (VisualRoot == null)
                return;
            ParticleEmitterV2.StopAll(VisualRoot.transform);
        }

        public void StopCasterEmission()
        {
            if (VisualRoot == null)
                return;

            CompositeProjectileLaunchHelper.SetPartVisualsVisible(VisualRoot.transform, false);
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

        public void Teardown()
        {
            if (VisualRoot == null)
                return;
            GameObject root = VisualRoot;
            VisualRoot = null;
            if (Application.isPlaying)
                Object.Destroy(root);
            else
                Object.DestroyImmediate(root);
        }
    }
}