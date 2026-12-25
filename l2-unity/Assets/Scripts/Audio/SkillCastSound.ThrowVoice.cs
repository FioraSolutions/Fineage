using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class SkillCastSound
{
    /// <summary>
    /// Throw-voice timing of one cast. The throw line (skillsoundgrp throwKinds: Throw / Shot / Notarget) belongs to the
    /// start of the cast's throw phase (MagicShot / MagicThrow / MagicNoTarget / MagicFriend), not to the release
    /// (HitTime − flight) where the *_shot SFX plays. A cast whose timeline has no throw phase keeps the old release cue.
    /// Keyed by the caster's schedule generation, which is bumped on every new cast and every cancel/death, so a
    /// superseded cast's state never leaks into the next one.
    /// </summary>
    sealed class ThrowVoiceCast
    {
        public int Generation;
        public int SkillId;
        public Entity Caster;
        public string Kind;
        public float StartTime;
        public float ReleaseSec;

        /// <summary>Timeline bound (plan built) — only then is <see cref="HasThrowPhase"/> known.</summary>
        public bool TimelineBound;
        public bool HasThrowPhase;
        public float ThrowStartSec;

        public bool Played;
        /// <summary>Release (timer or cast bar) already ran for this cast.</summary>
        public bool Released;
        /// <summary>Cancel / death / new cast ended this cast: a throw voice that has not started never plays.</summary>
        public bool Ended;
        /// <summary>The throw voice of this cast was started and has not been stopped.</summary>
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
        // A new cast of this caster supersedes the previous one: its pending throw voice is dropped, a playing one is
        // left to finish (the new cast's own cast voice replaces it on the shared voice channel only if it has one).
        _throwVoice[casterId] = new ThrowVoiceCast
        {
            Generation = generation,
            SkillId = skillId,
            Caster = caster,
            Kind = kind ?? "",
            StartTime = Time.realtimeSinceStartup,
            ReleaseSec = releaseSec,
        };
    }

    static bool TryGetThrowVoiceCast(int casterId, out ThrowVoiceCast cast)
    {
        return _throwVoice.TryGetValue(casterId, out cast) && cast != null &&
               IsScheduleCurrent(casterId, cast.Generation);
    }

    /// <summary>
    /// The cast plan is built (same for the hero, remote players and creatures): decide once whether this cast has a
    /// throw phase, and where it starts on the shared cast timeline.
    /// </summary>
    public static void OnCastTimelineBuilt(Entity caster, MagicSkillUseDto magic, SkillExecutionPlan plan)
    {
        if (caster == null || caster.Identity == null || magic == null || plan == null)
            return;
        int casterId = caster.Identity.Id;
        if (!TryGetThrowVoiceCast(casterId, out ThrowVoiceCast cast) || cast.SkillId != magic.SkillId || cast.TimelineBound)
            return;

        cast.TimelineBound = true;
        cast.HasThrowPhase = TryResolveThrowPhaseStart(plan, out float start);
        cast.ThrowStartSec = start;

        float now = Time.realtimeSinceStartup - cast.StartTime;
        if (!cast.HasThrowPhase)
        {
            // Fallback decided here, at timeline build: no throw phase → the throw voice stays on the release.
            if (cast.Released)
                PlayThrowVoice(casterId, cast, "release-fallback");
            return;
        }

        // Missed start (late bind / frame freeze): past the throw-phase start but not past the release → play now;
        // past the release → never.
        if (now + ThrowVoiceEpsilon >= cast.ThrowStartSec && IsBeforeReleaseCutoff(cast, now))
            PlayThrowVoice(casterId, cast, "timeline-missed-start");
    }

    const float ThrowVoiceEpsilon = 0.001f;

    /// <summary>
    /// Before the release, or — for an instant release (release at t = 0, which runs before the plan is built) — while
    /// the throw phase itself starts at t = 0.
    /// </summary>
    static bool IsBeforeReleaseCutoff(ThrowVoiceCast cast, float now)
    {
        if (!cast.Released)
            return now <= cast.ReleaseSec + ThrowVoiceEpsilon;
        // An instant release (t = 0) runs inside OnMagicSkillUse, before the plan exists: it is not "past release"
        // for a throw phase that itself starts at t = 0.
        return cast.ReleaseSec <= ThrowVoiceEpsilon && cast.ThrowStartSec <= ThrowVoiceEpsilon;
    }

    /// <summary>
    /// A cast override phase started playing on the caster's body. The throw phase is recognised by the phase type
    /// (the clip the plan put in the slot), not by its position in the cycle.
    /// </summary>
    public static void NotifyCastPhaseStarted(int casterId, string overrideClip)
    {
        if (!IsThrowPhaseClip(overrideClip))
            return;
        if (!TryGetThrowVoiceCast(casterId, out ThrowVoiceCast cast) || cast.Ended)
            return;
        if (cast.TimelineBound && !cast.HasThrowPhase)
            return;
        float now = Time.realtimeSinceStartup - cast.StartTime;
        if (cast.ReleaseSec > ThrowVoiceEpsilon && (cast.Released || now > cast.ReleaseSec + ThrowVoiceEpsilon))
        {
            Debug.Log("[CastSync] VOICE.throw skip past-release skill=" + cast.SkillId + " t=" + now.ToString("F3"));
            return;
        }
        if (!cast.TimelineBound)
        {
            // The phase itself proves the cast has a throw phase even if the plan hook did not bind.
            cast.TimelineBound = true;
            cast.HasThrowPhase = true;
            cast.ThrowStartSec = now;
        }
        PlayThrowVoice(casterId, cast, "throw-phase");
    }

    /// <summary>Release ran (timer or local cast bar). Plays the throw voice only for the no-throw-phase fallback.</summary>
    static void OnReleaseForThrowVoice(int casterId)
    {
        if (!_throwVoice.TryGetValue(casterId, out ThrowVoiceCast cast) || cast == null)
            return;
        if (cast.Generation != 0 && !IsScheduleCurrent(casterId, cast.Generation) && !cast.Ended)
            return;
        cast.Released = true;
        if (cast.Ended || !cast.TimelineBound || cast.HasThrowPhase)
            return;
        PlayThrowVoice(casterId, cast, "release-fallback");
    }

    static void PlayThrowVoice(int casterId, ThrowVoiceCast cast, string reason)
    {
        if (cast.Played || cast.Ended)
            return;
        cast.Played = true;
        if (string.IsNullOrEmpty(cast.Kind))
            return;
        float now = Time.realtimeSinceStartup - cast.StartTime;
        Debug.Log(
            "[CastSync] VOICE.throw skill=" + cast.SkillId +
            " reason=" + reason +
            " t=" + now.ToString("F3") +
            " throwStart=" + cast.ThrowStartSec.ToString("F3") +
            " release=" + cast.ReleaseSec.ToString("F3") +
            " kind=" + cast.Kind);
        cast.VoiceStarted = true;
        if (ThrowVoicePlaySinkForTests != null)
        {
            ThrowVoicePlaySinkForTests(casterId, cast.Kind);
            return;
        }
        Entity caster = cast.Caster;
        if (caster == null)
            return;
        InterludeSfx.PlaceAtCaster(caster.transform.position, caster == DomainPacketServices.LocalPlayer);
        PlayVoiceKind(caster, cast.Kind, cast.SkillId);
    }

    /// <summary>
    /// <summary>The caster died: a throw voice of its cast that is playing is stopped.</summary>
    public static void OnCasterDied(int casterId)
    {
        if (casterId > 0)
            EndThrowVoiceCast(casterId, true);
    }

    static void EndThrowVoiceCast(int casterId, bool died)
    {
        if (!_throwVoice.TryGetValue(casterId, out ThrowVoiceCast cast) || cast == null)
            return;
        cast.Ended = true;
        if (died && cast.VoiceStarted)
        {
            cast.VoiceStarted = false;
            ThrowVoiceStopSinkForTests?.Invoke(casterId);
            if (ThrowVoiceStopSinkForTests == null)
                InterludeSfx.StopVoice();
        }
    }

    /// <summary>
    /// True when the plan has a throw phase; <paramref name="startSec"/> is its start on the cast timeline (sum of the
    /// wall time of the phases before it). Phases are classified by type: a cast override whose clip is a throw clip.
    /// </summary>
    internal static bool TryResolveThrowPhaseStart(SkillExecutionPlan plan, out float startSec)
    {
        startSec = 0f;
        if (plan == null || plan.Phases == null || plan.Timing == null || plan.Timing.Cast == null)
            return false;
        IReadOnlyList<SkillPlanPhase> phases = plan.Phases;
        for (int i = 0; i < phases.Count; i++)
        {
            SkillPlanPhase phase = phases[i];
            if (phase.Playback == SkillPlanPlayback.CastOverride &&
                (IsThrowPhaseClip(phase.OverrideClip) || IsThrowPhaseClip(phase.Clip)))
            {
                // Phase walls are cumulative ends: the throw phase starts where the phase before it ends.
                startSec = i == 0 ? 0f : Mathf.Max(0f, plan.Timing.Cast.WallSecondsOf(phases[i - 1].StateIndex));
                return true;
            }
        }
        return false;
    }

    internal static bool IsThrowPhaseClip(string clip)
    {
        if (string.IsNullOrEmpty(clip))
            return false;
        string c = clip.Trim();
        return c.StartsWith("MagicShot", StringComparison.OrdinalIgnoreCase) ||
               c.StartsWith("MagicThrow", StringComparison.OrdinalIgnoreCase) ||
               c.StartsWith("MagicNoTarget", StringComparison.OrdinalIgnoreCase) ||
               c.StartsWith("MagicFriend", StringComparison.OrdinalIgnoreCase);
    }

    // ---- EditMode hooks ----
    internal static void ThrowVoiceBeginForTests(int casterId, Entity caster, int skillId, string kind, float releaseSec)
    {
        int gen = BumpScheduleGeneration(casterId);
        BeginThrowVoiceCast(casterId, gen, caster, skillId, kind, releaseSec);
    }

    internal static void ThrowVoiceReleaseForTests(int casterId) => OnReleaseForThrowVoice(casterId);

    internal static void ThrowVoiceEndForTests(int casterId, bool died) => EndThrowVoiceCast(casterId, died);

    /// <summary>Moves the cast start back so the cast looks <paramref name="seconds"/> old (late bind / frame freeze).</summary>
    internal static void ThrowVoiceAgeForTests(int casterId, float seconds)
    {
        if (_throwVoice.TryGetValue(casterId, out ThrowVoiceCast c) && c != null)
            c.StartTime -= seconds;
    }

    internal static bool ThrowVoicePlayedForTests(int casterId) =>
        _throwVoice.TryGetValue(casterId, out ThrowVoiceCast c) && c != null && c.Played;
}
