using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class SkillCastSound
{
    /// <summary>
    /// Release-time throw voice (skillsoundgrp *_throw: Throw / Shot / Notarget) for one cast. It plays once in
    /// <see cref="PlayRelease"/> at HitTime − flight together with *_shot — matching Interlude TriggerShot /
    /// AnimNotify_AttackShot (see native-cast-sound-evidence.md; Elbera static unpack of engine.dll).
    /// Keyed by caster schedule generation (bumped on new cast / cancel / death) so superseded casts never leak.
    /// </summary>
    sealed class ThrowVoiceCast
    {
        public int Generation;
        public int SkillId;
        public Entity Caster;
        public string Kind;
        public float StartTime;
        public float ReleaseSec;
        public bool Played;
        /// <summary>Cancel / death / supersede / despawn before release: pending voice must not play at release.</summary>
        public bool VoiceDropped;
        /// <summary>This cast's throw voice started and has not been stopped.</summary>
        public bool VoiceStarted;
    }

    static readonly Dictionary<int, ThrowVoiceCast> _throwVoice = new Dictionary<int, ThrowVoiceCast>();

    /// <summary>Test sink: receives (casterId, kind) for every throw voice the cast logic decides to play.</summary>
    internal static Action<int, string> ThrowVoicePlaySinkForTests;
    /// <summary>Test sink: receives casterId for every stop of a playing throw voice.</summary>
    internal static Action<int> ThrowVoiceStopSinkForTests;

    static void BeginThrowVoiceCast(int casterId, int generation, Entity caster, int skillId, string kind, float releaseSec)
    {
        if (casterId <= 0)
            return;
        ClaimCastVoiceChannel(casterId);
        _throwVoice[casterId] = new ThrowVoiceCast
        {
            Generation = generation,
            SkillId = skillId,
            Caster = caster,
            Kind = kind ?? "",
            StartTime = Time.time,
            ReleaseSec = releaseSec,
        };
    }

    static bool TryGetThrowVoiceCast(int casterId, out ThrowVoiceCast cast)
    {
        return _throwVoice.TryGetValue(casterId, out cast) && cast != null &&
               IsScheduleCurrent(casterId, cast.Generation);
    }

    /// <summary>Called from <see cref="PlayRelease"/> after ShotPlayed is claimed for this release.</summary>
    static void PlayThrowVoiceAtRelease(int casterId, string throwVoiceKind, float t, float planned)
    {
        if (!TryGetThrowVoiceCast(casterId, out ThrowVoiceCast cast))
            return;
        if (cast.VoiceDropped || cast.Played)
            return;
        string kind = !string.IsNullOrEmpty(throwVoiceKind) ? throwVoiceKind : cast.Kind;
        PlayThrowVoice(casterId, cast, kind, "release", t, planned);
    }

    static void PlayThrowVoice(int casterId, ThrowVoiceCast cast, string kind, string reason, float t, float planned)
    {
        if (cast.Played || cast.VoiceDropped)
            return;
        cast.Played = true;
        if (string.IsNullOrEmpty(kind))
            return;
        Debug.Log(
            "[CastSync] VOICE.throw skill=" + cast.SkillId +
            " reason=" + reason +
            " t=" + t.ToString("F3") +
            " planned=" + planned.ToString("F3") +
            " kind=" + kind);
        cast.VoiceStarted = true;
        ClaimCastVoiceChannel(casterId);
        if (ThrowVoicePlaySinkForTests != null)
        {
            ThrowVoicePlaySinkForTests(casterId, kind);
            return;
        }
        Entity caster = cast.Caster;
        if (caster == null)
            return;
        PlayVoiceKind(caster, kind, cast.SkillId);
    }

    /// <summary>The caster died: a playing throw voice of its cast is stopped.</summary>
    public static void OnCasterDied(int casterId)
    {
        if (casterId > 0)
            EndThrowVoiceCast(casterId, died: true, dropPendingVoice: true);
    }

    /// <param name="died">Stop a voice that already started (death overlap).</param>
    /// <param name="dropPendingVoice">
    /// Non-completed end before release: drop a voice that has not played yet. Must not be set on
    /// <see cref="SkillCastEndReason.Completed"/> so a completed end that races ahead of the release timer still allows
    /// the release voice once at HitTime − flight (flight = 0 self-casts).
    /// </param>
    static void EndThrowVoiceCast(int casterId, bool died, bool dropPendingVoice)
    {
        if (!_throwVoice.TryGetValue(casterId, out ThrowVoiceCast cast) || cast == null)
            return;
        if (dropPendingVoice)
            cast.VoiceDropped = true;
        if (died && cast.VoiceStarted)
        {
            cast.VoiceStarted = false;
            _castVoiceCasters.Remove(casterId);
            ThrowVoiceStopSinkForTests?.Invoke(casterId);
            if (ThrowVoiceStopSinkForTests == null)
                InterludeSfx.StopCastVoice(casterId);
        }
    }

    // ---- EditMode hooks ----
    internal static void ThrowVoiceBeginForTests(int casterId, Entity caster, int skillId, string kind, float releaseSec)
    {
        int gen = BumpScheduleGeneration(casterId);
        ClaimCastSfxChannel(casterId);
        BeginThrowVoiceCast(casterId, gen, caster, skillId, kind, releaseSec);
        _pending[casterId] = new PendingCast
        {
            ThrowVoiceKind = kind ?? "",
            ShotPlayed = false,
            StartTime = Time.time,
            ShotDelaySec = releaseSec,
            SkillId = skillId,
            ScheduleGeneration = gen,
        };
    }

    internal static void ThrowVoiceReleaseForTests(int casterId)
    {
        float t = 0f;
        float planned = 0f;
        int skillId = 0;
        string throwKind = "";
        if (_pending.TryGetValue(casterId, out PendingCast pending))
        {
            if (pending.ShotPlayed)
                return;
            pending.ShotPlayed = true;
            _pending[casterId] = pending;
            t = Time.time - pending.StartTime;
            planned = pending.ShotDelaySec;
            skillId = pending.SkillId;
            throwKind = pending.ThrowVoiceKind;
        }
        else if (TryGetThrowVoiceCast(casterId, out ThrowVoiceCast cast))
        {
            t = Time.time - cast.StartTime;
            planned = cast.ReleaseSec;
            skillId = cast.SkillId;
            throwKind = cast.Kind;
        }

        PlayThrowVoiceAtRelease(casterId, throwKind, t, planned);
    }

    internal static void PlayReleaseForTests(
        int casterId,
        Entity caster,
        string shotClip,
        string throwVoiceKind,
        string reason,
        int skillId = 0,
        int skillLevel = 1)
    {
        if (skillId > 0)
        {
            if (_pending.TryGetValue(casterId, out PendingCast pending))
            {
                pending.SkillId = skillId;
                pending.SkillLevel = skillLevel > 0 ? skillLevel : 1;
                _pending[casterId] = pending;
            }
            else
            {
                _pending[casterId] = new PendingCast
                {
                    SkillId = skillId,
                    SkillLevel = skillLevel > 0 ? skillLevel : 1,
                    StartTime = Time.time,
                };
            }
        }

        PlayRelease(casterId, caster, shotClip, throwVoiceKind, reason);
    }

    internal static void ThrowVoiceEndForTests(int casterId, bool died) =>
        EndThrowVoiceCast(casterId, died, dropPendingVoice: true);

    internal static bool ThrowVoiceDroppedForTests(int casterId) =>
        _throwVoice.TryGetValue(casterId, out ThrowVoiceCast c) && c != null && c.VoiceDropped;

    internal static bool ThrowVoicePlayedForTests(int casterId) =>
        _throwVoice.TryGetValue(casterId, out ThrowVoiceCast c) && c != null && c.Played;
}