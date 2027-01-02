using UnityEngine;

public static partial class SkillCastSound
{
    static readonly System.Collections.Generic.Dictionary<int, int> _releaseTimerGeneration =
        new System.Collections.Generic.Dictionary<int, int>();
    static readonly System.Collections.Generic.Dictionary<int, int> _explodeTimerGeneration =
        new System.Collections.Generic.Dictionary<int, int>();

    static float CastClockNow => Time.time;

    static float ElapsedSinceCastStart(float castStartTime) => CastClockNow - castStartTime;

    /// <summary>Wall time (seconds from <paramref name="castStartTime"/>) → remaining delay from now.</summary>
    static float RemainingCastDelaySec(float wallSecondsFromCastStart, float castStartTime) =>
        Mathf.Max(0f, wallSecondsFromCastStart - ElapsedSinceCastStart(castStartTime));

    static void InvalidateReleaseTimers(int casterId)
    {
        if (casterId <= 0)
            return;
        int next = 1;
        if (_releaseTimerGeneration.TryGetValue(casterId, out int current))
            next = current + 1;
        _releaseTimerGeneration[casterId] = next;
    }

    static void InvalidateExplodeTimers(int casterId)
    {
        if (casterId <= 0)
            return;
        int next = 1;
        if (_explodeTimerGeneration.TryGetValue(casterId, out int current))
            next = current + 1;
        _explodeTimerGeneration[casterId] = next;
    }

    static void InvalidateCastBackupTimers(int casterId)
    {
        InvalidateReleaseTimers(casterId);
        InvalidateExplodeTimers(casterId);
    }

    static void ScheduleReleaseTimer(
        int casterId,
        int scheduleGeneration,
        Entity caster,
        string shotClip,
        string throwVoice,
        float delaySeconds,
        string label)
    {
        if (casterId <= 0 || scheduleGeneration <= 0)
            return;

        InvalidateReleaseTimers(casterId);
        int releaseGen = _releaseTimerGeneration[casterId];
        Entity casterCapture = caster;
        float delay = Mathf.Max(0f, delaySeconds);
        InterludeSfx.PlayAfterScaled(delay, () =>
        {
            if (!IsScheduleCurrent(casterId, scheduleGeneration))
                return;
            if (!_releaseTimerGeneration.TryGetValue(casterId, out int live) || live != releaseGen)
                return;
            PlayRelease(casterId, casterCapture, shotClip, throwVoice, label);
        });
    }

    static void ScheduleExplodeTimer(
        int casterId,
        int scheduleGeneration,
        float delaySeconds,
        Vector3 impactFallback)
    {
        if (casterId <= 0 || scheduleGeneration <= 0)
            return;

        InvalidateExplodeTimers(casterId);
        int explodeGen = _explodeTimerGeneration[casterId];
        float delay = Mathf.Max(0f, delaySeconds);
        InterludeSfx.PlayAfterScaled(delay, () =>
        {
            if (!IsScheduleCurrent(casterId, scheduleGeneration))
                return;
            if (!_explodeTimerGeneration.TryGetValue(casterId, out int live) || live != explodeGen)
                return;
            Vector3 hitPos = impactFallback;
            if (_pending.TryGetValue(casterId, out PendingCast explodePending))
                hitPos = ResolveImpactWorldPosition(explodePending);
            TryPlayExplode(casterId, hitPos, "timer");
        });
    }

    static float InitialPacketReleaseDelaySec(MagicSkillUseDto dto, Entity caster)
    {
        Transform targetTf = ResolveTargetTransform(caster, dto.TargetId);
        bool selfCast = IsSelfCastTarget(caster, dto.TargetId, targetTf);
        float flightMs = SetupDurationHelper.ResolveMagicFlightTimeMs(dto.SkillId, dto.SkillLvl, selfCast);
        return Mathf.Max(0f, (dto.HitTime - flightMs) / 1000f);
    }

    /// <summary>
    /// Plan timing is applied on the caster (<see cref="Entity.ApplyCastTiming"/>). Re-schedules the release backup to the
    /// plan release wall measured from the cast audio start at <see cref="OnMagicSkillUse"/> (same clock:
    /// <see cref="SkillTimelinePlanResolver.ReleaseNotifyMilliseconds"/>), not from this call.
    /// </summary>
    public static void OnCastTimingApplied(Entity entity, SkillPlanTiming timing)
    {
        if (entity == null || timing == null || entity.Identity == null)
            return;
        int casterId = entity.Identity.Id;
        if (!_pending.TryGetValue(casterId, out PendingCast pending))
            return;

        InvalidateCastBackupTimers(casterId);
        float releaseSec = SkillTimelinePlanResolver.ReleaseNotifyMilliseconds(timing) / 1000f;
        float hitMs = timing.ServerCastMs;
        float explodeWallSec = 0f;
        if (HasAnyCue(pending.ExplodeCue, pending.ExpEffects) || !string.IsNullOrEmpty(pending.ExplodeClip))
            explodeWallSec = Mathf.Max(releaseSec + 0.05f, hitMs / 1000f);

        float castStartTime = pending.StartTime;
        pending.ShotDelaySec = releaseSec;
        pending.HitTimeMs = hitMs;
        _pending[casterId] = pending;

        if (_throwVoice.TryGetValue(casterId, out ThrowVoiceCast throwCast))
            throwCast.ReleaseSec = releaseSec;

        int scheduleGeneration = pending.ScheduleGeneration;
        ScheduleReleaseTimer(
            casterId,
            scheduleGeneration,
            entity,
            pending.ShotClip,
            pending.ThrowVoiceKind,
            RemainingCastDelaySec(releaseSec, castStartTime),
            "timer");

        if (explodeWallSec > 0f)
        {
            ScheduleExplodeTimer(
                casterId,
                scheduleGeneration,
                RemainingCastDelaySec(explodeWallSec, castStartTime),
                pending.ImpactFallbackPos);
        }
    }

    /// <summary>Cast clip AttackShot / OnAnimationShoot — release SFX at the animation wall.</summary>
    public static void NotifyReleaseFromAnimation(int casterObjectId)
    {
        if (casterObjectId <= 0)
            return;
        if (!_pending.TryGetValue(casterObjectId, out PendingCast pending) || pending.ShotPlayed)
            return;

        Entity caster = ResolveCasterForRelease(casterObjectId);
        PlayRelease(casterObjectId, caster, pending.ShotClip, pending.ThrowVoiceKind, "anim");
    }

    static Entity ResolveCasterForRelease(int casterObjectId)
    {
        Entity local = DomainPacketServices.LocalPlayer;
        if (local != null && local.Identity != null && local.Identity.Id == casterObjectId)
            return local;
        World world = WorldApplyPacketServices.GameWorld ?? GamePacketServices.GameWorld;
        return world != null ? world.GetEntityNoLockSync(casterObjectId) : null;
    }
}