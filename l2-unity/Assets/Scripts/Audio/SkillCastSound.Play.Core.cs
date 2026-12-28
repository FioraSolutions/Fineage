using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public static partial class SkillCastSound
{
    static readonly HashSet<string> SoundRowMissLogged = new HashSet<string>(StringComparer.Ordinal);

    static void LogMissingSoundRow(int skillId, int level)
    {
        string key = skillId + "@" + level;
        if (!SoundRowMissLogged.Add(key))
            return;

        Debug.LogError(
            "[SkillCastSound] no skillsoundgrp row skillId=" + skillId +
            " level=" + level +
            " (original has no cast/shot/voice; not inventing a stem).");
    }

    public static void OnMagicSkillUse(Entity caster, MagicSkillUseDto dto)
    {
        if (caster == null || dto == null)
            return;
        // A charge plays its own activation sound; an Interlude toggle has no skillsoundgrp row and no hero voice at all —
        // the original client only flips the toggle marker (a "war_cry" here was the invented grunt on Vicious Stance).
        if (dto.Kind == MagicSkillUseKind.Charge || dto.Kind == MagicSkillUseKind.Toggle)
            return;

        EnsureGrpLoaded();
        int casterId = caster.Identity != null ? caster.Identity.Id : 0;
        // A new cast supersedes the previous cast of this caster: finalize the old one BEFORE this cast's audio starts,
        // so stopping the old cast can never mute the new one.
        SupersedePreviousAudioCast(casterId);
        int scheduleGeneration = BumpScheduleGeneration(casterId);
        SkillCastEndLedger.BeginAudioCast(casterId, scheduleGeneration, dto.SkillId);
        SkillCastEndLedger.NoteNewCast(casterId);
        Vector3 pos = caster.transform.position;
        InterludeSfx.PlaceAtCaster(pos, caster == DomainPacketServices.LocalPlayer);

        SkillSoundRow row;
        bool fromGrp = TryGetRow(dto.SkillId, dto.SkillLvl, out row);

        SkillSoundCue castCue = fromGrp ? row.CastCue : default;
        SkillSoundCue shotCue = fromGrp ? row.ShotCue : default;
        SkillSoundCue explodeCue = fromGrp ? row.ExplodeCue : default;
        SkillSoundCue[] shotEffects = fromGrp ? row.ShotEffects : Array.Empty<SkillSoundCue>();
        SkillSoundCue[] expEffects = fromGrp ? row.ExpEffects : Array.Empty<SkillSoundCue>();
        string castClip = fromGrp ? row.Cast : null;
        string shotClip = fromGrp ? row.Shot : null;
        string explodeClip = fromGrp ? row.Explode : null;
        // skillsoundgrp voice slots. Scrolls/potions/items have empty kinds — no hero voice.
        // Only invent VoiceKindFor / "Shot" when the skill is missing from the table entirely.
        string castVoice = fromGrp ? KindForRace(row.Kinds, caster) : null;
        string throwVoice = fromGrp ? KindForRace(row.ThrowKinds, caster) : null;

        string key = KeyFor(dto.SkillId, dto.SkillLvl);
        // No skillsoundgrp row means the original client has no cast, shot, or hero voice.
        // Do not invent {name}_cast / {name}_shot / a Shot voice.
        if (!fromGrp)
            LogMissingSoundRow(dto.SkillId, dto.SkillLvl);

        // Packet HitTime ≈ impact; projectile leaves at HitTime − flight.
        // Same ResolveMagicFlightTimeMs as READY_TO_ACT / MagicCastData (not explode-gated).
        // A self cast (Escape Shackle, Ultimate Evasion, Dash…) has nothing flying: release and the
        // throw voice belong on the packet HitTime, not on a fake flight that lands a shout seconds
        // after the animation already ended.
        Transform targetTf = ResolveTargetTransform(caster, dto.TargetId);
        bool selfCast = IsSelfCastTarget(caster, dto.TargetId, targetTf);
        float flightMs = SetupDurationHelper.ResolveMagicFlightTimeMs(dto.SkillId, dto.SkillLvl, selfCast);
        float shotDelay = Mathf.Max(0f, (dto.HitTime - flightMs) / 1000f);

        float castLen = ClipLengthSec(SfxRoot, castClip);
        float shotLen = ClipLengthSec(SfxRoot, shotClip);
        float voiceLen = VoiceClipLengthSec(caster, castVoice);
        float explodeDelay = 0f;
        if (HasAnyCue(explodeCue, expEffects) || !string.IsNullOrEmpty(explodeClip))
            explodeDelay = Mathf.Max(shotDelay + 0.05f, dto.HitTime / 1000f);
        float hitSec = dto.HitTime / 1000f;

        Entity impactTargetEntity = ResolveImpactTargetEntity(caster, dto.TargetId, targetTf);
        int impactTargetId = impactTargetEntity != null && impactTargetEntity.Identity != null
            ? impactTargetEntity.Identity.Id
            : dto.TargetId > 0 ? dto.TargetId : 0;
        Vector3 impactFallback = targetTf != null ? targetTf.position : pos;

        Debug.Log(
            "[CastSync] PIPELINE.start skill=" + dto.SkillId +
            " lv=" + dto.SkillLvl +
            " hitMs=" + dto.HitTime.ToString("F0") +
            " flightMs=" + flightMs.ToString("F0") +
            " fromGrp=" + fromGrp +
            " key=" + (key ?? "-") +
            "\n  t=0.000  CAST_SFX+VOICE  cast=" + (castClip ?? "-") +
            " len=" + castLen.ToString("F2") +
            " voice=" + (castVoice ?? "-") + " vLen=" + voiceLen.ToString("F2") +
            "\n  t=" + shotDelay.ToString("F3") +
            "  RELEASE  StopCast + SHOT + THROW  shot=" + (shotClip ?? "-") +
            " len=" + shotLen.ToString("F2") +
            " throw=" + (throwVoice ?? "-") +
            "\n  t=" + explodeDelay.ToString("F3") +
            "  EXPLODE  clip=" + (explodeClip ?? "-") +
            "\n  t=" + hitSec.ToString("F3") +
            "  BAR_EMPTY (gauge HitTime)" +
            "\n  note=anim speeds/walls come later in ANIM.setup; compare BAR.tick remainPct vs these t=");

        // 1) Cast SFX + cast-time hero voice (sub / Element / White / …).
        if (castCue.HasClip)
        {
            PlayCue(castCue, "cast", dto.SkillId, pos, true, asCast: true);
            SkillCastEndLedger.TagCastChannel(casterId);
        }
        PlayVoiceKind(caster, castVoice, dto.SkillId);

        _pending[casterId] = new PendingCast
        {
            ShotClip = shotClip ?? "",
            ExplodeClip = explodeClip ?? "",
            ThrowVoiceKind = throwVoice ?? "",
            ShotCue = shotCue,
            ExplodeCue = explodeCue,
            ShotEffects = shotEffects ?? Array.Empty<SkillSoundCue>(),
            ExpEffects = expEffects ?? Array.Empty<SkillSoundCue>(),
            ShotPlayed = false,
            ExplodePlayed = false,
            StartTime = Time.realtimeSinceStartup,
            HitTimeMs = dto.HitTime,
            ShotDelaySec = shotDelay,
            SkillId = dto.SkillId,
            ScheduleGeneration = scheduleGeneration,
            ImpactTargetId = impactTargetId,
            ImpactTargetEntity = impactTargetEntity,
            ImpactFallbackPos = impactFallback,
        };
        if (caster == DomainPacketServices.LocalPlayer)
            _localReleaseCasterId = casterId;
        BeginThrowVoiceCast(casterId, scheduleGeneration, caster, dto.SkillId, throwVoice, shotDelay);

        string shotCapture = shotClip ?? "";
        string throwCapture = throwVoice ?? "";
        Entity casterCapture = caster;
        int idCapture = casterId;
        int releaseGen = scheduleGeneration;
        InterludeSfx.PlayAfter(shotDelay, () =>
        {
            if (!IsScheduleCurrent(idCapture, releaseGen))
                return;
            PlayRelease(idCapture, casterCapture, shotCapture, throwCapture, "timer");
        });

        // Explode backup if projectile callback missed (impact ≈ HitTime in Fineage timing).
        if (HasAnyCue(explodeCue, expEffects) || !string.IsNullOrEmpty(explodeClip))
        {
            int explodeGen = scheduleGeneration;
            InterludeSfx.PlayAfter(explodeDelay, () =>
            {
                if (!IsScheduleCurrent(casterId, explodeGen))
                    return;
                Vector3 hitPos = impactFallback;
                if (_pending.TryGetValue(casterId, out PendingCast explodePending))
                    hitPos = ResolveImpactWorldPosition(explodePending);
                TryPlayExplode(casterId, hitPos, "timer");
            });
        }
    }

    /// <summary>Invalidates delayed RELEASE / EXPLODE timers for this caster (re-cast, cancel, despawn).</summary>
    public static void EndCast(int casterId) => EndCast(casterId, null);

    /// <summary>
    /// Invalidates delayed RELEASE / EXPLODE timers for this caster (re-cast, cancel, despawn, death).
    /// A throw voice that has not started is dropped; one already playing finishes, except on death
    /// (<paramref name="reason"/> "die"), where it is stopped so it does not overlap the death voice.
    /// </summary>
    public static void EndCast(int casterId, string reason)
    {
        if (casterId <= 0)
            return;
        if (reason == null)
        {
            // Legacy / test reset: drop schedules without touching playing channels.
            EndThrowVoiceCast(casterId, died: false, dropPendingVoice: true);
            BumpScheduleGeneration(casterId);
            _pending.Remove(casterId);
            if (_localReleaseCasterId == casterId)
                _localReleaseCasterId = 0;
            return;
        }
        EndCastWithReason(casterId, SkillCastEndLedger.ReasonFromText(reason), reason);
    }

    /// <summary>
    /// Unified audio end of the caster's current cast. First reason wins. Before release, a non-completed end cancels
    /// the pending release / explode timers and stops this cast's *_cast and cast / throw voices — only if the shared
    /// channel still belongs to this cast. After release (or on Completed) nothing playing is touched.
    /// </summary>
    public static void EndCastWithReason(int casterId, SkillCastEndReason reason, string detail)
    {
        if (casterId <= 0)
            return;
        SkillCastEndLedger.CastEndRecord record = SkillCastEndLedger.CurrentOf(casterId);
        if (record != null && record.Ended)
        {
            Debug.Log("[CastSync] CAST.end SKIP already-ended caster=" + casterId + " first=" + record.Reason +
                      " again=" + reason + " hasReleased=" + record.HasReleased);
            return;
        }

        bool hasReleased = record != null && record.HasReleased;
        if (record == null && _pending.TryGetValue(casterId, out PendingCast known) && known.ShotPlayed)
            hasReleased = true;
        bool died = reason == SkillCastEndReason.CasterDied;
        bool stopPlaying = reason != SkillCastEndReason.Completed && !hasReleased;

        if (record != null)
        {
            record.Ended = true;
            record.Reason = reason;
            record.SuppressPendingParts = stopPlaying;
        }

        bool stoppedCast = false;
        bool stoppedVoice = false;
        if (stopPlaying)
        {
            EndThrowVoiceCast(casterId, died, dropPendingVoice: true);
            BumpScheduleGeneration(casterId);
            _pending.Remove(casterId);
            if (_localReleaseCasterId == casterId)
                _localReleaseCasterId = 0;
            if (record == null
                    ? (SkillCastEndLedger.CastChannelCaster == 0 || SkillCastEndLedger.CastChannelCaster == casterId)
                    : SkillCastEndLedger.CastChannelOwnedBy(record))
            {
                stoppedCast = true;
                if (CastStopSinkForTests != null)
                    CastStopSinkForTests(casterId);
                else
                    InterludeSfx.StopCast();
                SkillCastEndLedger.ClearCastChannelOwner();
            }
            if (record == null
                    ? (SkillCastEndLedger.VoiceChannelCaster == 0 || SkillCastEndLedger.VoiceChannelCaster == casterId)
                    : SkillCastEndLedger.VoiceChannelOwnedBy(record))
            {
                stoppedVoice = true;
                if (ThrowVoiceStopSinkForTests == null)
                    InterludeSfx.StopVoice();
                SkillCastEndLedger.ClearVoiceChannelOwner();
            }
        }
        else
        {
            // Completed, or ended after release: scheduled explode / impact stays, a playing throw voice finishes.
            // Death still stops the throw voice so it never overlaps the death voice.
            // Launched may set HasReleased before local PlayRelease; still drop pending voice on non-completed ends.
            bool shotPlayed = _pending.TryGetValue(casterId, out PendingCast p) && p.ShotPlayed;
            EndThrowVoiceCast(casterId, died,
                dropPendingVoice: reason != SkillCastEndReason.Completed && !shotPlayed);
        }

        SkillCastEndLedger.OnCastAudioEnded(casterId);

        Debug.Log(
            "[CastSync] CAST.end caster=" + casterId +
            " reason=" + reason +
            " detail=" + (detail ?? "-") +
            " hasReleased=" + hasReleased +
            " stopPlaying=" + stopPlaying +
            " stoppedCastSfx=" + stoppedCast +
            " stoppedVoice=" + stoppedVoice +
            " t=" + Time.realtimeSinceStartup.ToString("F3"));
    }

    /// <summary>Test sink: receives casterId when a cancelled cast's *_cast channel is stopped.</summary>
    internal static System.Action<int> CastStopSinkForTests;

    /// <summary>New cast of the caster: finalize the previous cast as Superseded (before the new audio starts).</summary>
    static void SupersedePreviousAudioCast(int casterId)
    {
        SkillCastEndLedger.CastEndRecord previous = SkillCastEndLedger.CurrentOf(casterId);
        if (previous == null || previous.Ended)
            return;
        EndCastWithReason(casterId, SkillCastEndReason.Superseded, "superseded-by-new-cast");
    }

    static int BumpScheduleGeneration(int casterId)
    {
        if (casterId <= 0)
            return 0;
        int next = 1;
        if (_scheduleGeneration.TryGetValue(casterId, out int current))
            next = current + 1;
        _scheduleGeneration[casterId] = next;
        return next;
    }

    static bool IsScheduleCurrent(int casterId, int generation)
    {
        if (casterId <= 0 || generation <= 0)
            return false;
        return _scheduleGeneration.TryGetValue(casterId, out int current) && current == generation;
    }

    internal static int ScheduleGenerationForTests(int casterId) =>
        _scheduleGeneration.TryGetValue(casterId, out int g) ? g : 0;

    internal static bool TryGetPendingExplodeState(int casterId, out bool pendingExplode, out bool explodePlayed)
    {
        pendingExplode = false;
        explodePlayed = false;
        if (!_pending.TryGetValue(casterId, out PendingCast pending))
            return false;
        pendingExplode = pending.PendingExplode;
        explodePlayed = pending.ExplodePlayed;
        return true;
    }

    internal static bool TryGetPendingImpactAnchorForTests(
        int casterId,
        out int targetId,
        out Entity targetEntity,
        out Vector3 fallback)
    {
        targetId = 0;
        targetEntity = null;
        fallback = default;
        if (!_pending.TryGetValue(casterId, out PendingCast pending))
            return false;
        targetId = pending.ImpactTargetId;
        targetEntity = pending.ImpactTargetEntity;
        fallback = pending.ImpactFallbackPos;
        return true;
    }

    internal static Vector3 ResolveImpactWorldPositionForTests(int targetId, Entity targetEntity, Vector3 fallback) =>
        ResolveImpactWorldPosition(new PendingCast
        {
            ImpactTargetId = targetId,
            ImpactTargetEntity = targetEntity,
            ImpactFallbackPos = fallback,
        });

    internal static float ExplodeCueRadiusForTests(int skillId)
    {
        EnsureGrpLoaded();
        if (_bySkill != null && _bySkill.TryGetValue(skillId, out SkillSoundRow row))
            return EffectiveImpactRadius(row.ExplodeCue);
        return Ue2SoundAudibility.TransientSoundRadiusUu;
    }
}
