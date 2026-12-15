using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The animation animator-speed of the three cast phases (Mid / End / Shot). Computed once, with the plan
/// (<see cref="CastPhaseTimingMath.Compute"/>, carried by <see cref="SkillPlanTiming.Cast"/>); the run hands it to the
/// animation layer and every reader (cast playable, state behaviours) takes the speed of its phase from there.
/// <see cref="MagicCastData"/> no longer has speed fields (#2178).
/// </summary>
public sealed class CastPhaseSpeeds
{
    public readonly float Mid;
    public readonly float End;
    public readonly float Shot;

    public CastPhaseSpeeds(float mid, float end, float shot)
    {
        Mid = mid;
        End = end;
        Shot = shot;
    }

    /// <summary>State 0 = CastMid / first swing, 1 = CastEnd / second swing, anything later = MagicShot / last swing.</summary>
    public float ForState(int stateIndex)
    {
        if (stateIndex <= 0)
            return Mid;
        if (stateIndex == 1)
            return End;
        return Shot;
    }

    /// <summary>
    /// The state index of phase <paramref name="i"/> of a plan: a cast slot by its name, a combat swing by its ordinal among
    /// the combat swings before it (so a plan that mixes cast slots and swings still starts its swings at Mid).
    /// </summary>
    public static int StateIndexOf(System.Collections.Generic.IReadOnlyList<SkillPlanPhase> phases, int i)
    {
        if (phases[i].Playback == SkillPlanPlayback.CastOverride)
            return StateIndexOfSlot(phases[i].Trigger);
        int ordinal = 0;
        for (int k = 0; k < i; k++)
        {
            if (phases[k].Playback == SkillPlanPlayback.CombatTrigger)
                ordinal++;
        }
        return ordinal;
    }

    /// <summary>
    /// The state index of a cast phase by its slot name (CastMid → 0, MagicShot / MagicShot2P → 2, CastEnd / CastEnd2P → 1),
    /// the same mapping the cast playable uses.
    /// </summary>
    public static int StateIndexOfSlot(string slot)
    {
        if (string.IsNullOrEmpty(slot))
            return 1;
        if (slot.StartsWith("CastMid", StringComparison.Ordinal))
            return 0;
        if (slot.StartsWith("MagicShot", StringComparison.Ordinal))
            return 2;
        return 1;
    }
}

/// <summary>A log line the cast timing math wants written when the timing is applied (kept out of the pure math).</summary>
public readonly struct CastTimingLog
{
    public readonly bool Warning;
    public readonly string Text;

    public CastTimingLog(bool warning, string text)
    {
        Warning = warning;
        Text = text;
    }
}

/// <summary>Everything the cast timing math derives from <see cref="SkillPlanTiming"/>. Immutable result.</summary>
public sealed class CastPhaseTiming
{
    public CastPhaseSpeeds Speeds { get; internal set; }
    public float HitTime;
    public float FlightTime;
    public float ServerTimeToShoot;
    public float AdjustedShootWindowSeconds;
    public float AnimatorWallPenaltySeconds;
    public float ShotEventTime;
    public float DurMid;
    public float DurEnd;
    public float DurShot;
    public float AnimationShotAtSeconds;
    public float PhaseWallMidSeconds;
    public float PhaseWallEndSeconds;
    public float PhaseWallShotSeconds;
    public readonly List<CastTimingLog> Logs = new List<CastTimingLog>();
    public string SetupLogTail;

    /// <summary>Wall seconds of the phase with state index <paramref name="stateIndex"/> (0 Mid, 1 End, later Shot — as <see cref="CastPhaseSpeeds"/>).</summary>
    public float WallSecondsOf(int stateIndex) =>
        stateIndex == 0 ? PhaseWallMidSeconds : stateIndex == 1 ? PhaseWallEndSeconds : PhaseWallShotSeconds;
}

/// <summary>
/// Client cast timing from the server hit time and the clip lengths (APawn::InitSkillProcess, checked against
/// SkillTiming.log): the speed of every phase, the wall seconds each phase takes and the AttackShot moment.
/// Moved unchanged out of <see cref="MagicCastData"/> (#2178) so the plan owns the speeds. Pure: no clock, no logging.
/// </summary>
public static class CastPhaseTimingMath
{
    // Wall-penalty experiments of the old MagicCastData stay off, as before.
    private static readonly bool WallPenaltyDisabled = true;
    private const float CastShootWindowFixedOffsetSeconds = 0.15f;
    private const float WallPenaltyClampHitMinSeconds = 2f;
    private const float WallPenaltyClampHitMaxSeconds = 8f;
    private const float WallPenaltySecondsMin = 0.07f;
    private const float WallPenaltySecondsMax = 0.15f;
    private const float ClientFramesPerSecond = 30f;
    private const float UnityClipFramesPerSecond = 24f;
    private const float ClientChainSlackSeconds = 0.2f;
    private const float ClientFirstClipFactorSeconds = 0.15f;

    private sealed class State
    {
        public CastPhaseTiming Result;
        public float SpeedMid = 1f, SpeedEnd = 1f, SpeedShot = 1f;
        public int ClipCount, FillerIndex;
        public float Dur0, Dur1, Dur2, Play0, Play1, Play2;
    }

    public static CastPhaseTiming Compute(
        float serverHitMs, float flyMs, IReadOnlyList<float> clipsDurations, float shotEventTime,
        int castStyle, bool mixCombo)
    {
        var s = new State { Result = new CastPhaseTiming() };
        CastPhaseTiming r = s.Result;
        r.HitTime = serverHitMs / 1000f;
        r.FlightTime = flyMs / 1000f;
        r.ServerTimeToShoot = Mathf.Max(0.01f, r.HitTime - r.FlightTime);

        if (WallPenaltyDisabled)
        {
            r.AnimatorWallPenaltySeconds = 0f;
            r.AdjustedShootWindowSeconds = Mathf.Max(0.01f, r.ServerTimeToShoot - CastShootWindowFixedOffsetSeconds);
        }
        else
        {
            float hitClamped = Mathf.Clamp(r.HitTime, WallPenaltyClampHitMinSeconds, WallPenaltyClampHitMaxSeconds);
            float penaltyTLinear = Mathf.InverseLerp(
                WallPenaltyClampHitMinSeconds, WallPenaltyClampHitMaxSeconds, hitClamped);
            r.AnimatorWallPenaltySeconds = Mathf.Lerp(WallPenaltySecondsMin, WallPenaltySecondsMax, penaltyTLinear);
            r.AdjustedShootWindowSeconds = Mathf.Max(0.01f, r.ServerTimeToShoot - r.AnimatorWallPenaltySeconds);
        }

        float durMid = GetDurationSafe(clipsDurations, 0);
        float durEnd = GetDurationSafe(clipsDurations, 1);
        float durShot = GetDurationSafe(clipsDurations, 2);
        r.DurMid = durMid;
        r.DurEnd = durEnd;
        r.DurShot = durShot;

        bool hasMidPhase = durMid > 0f;
        bool hasEndPhase = durEnd > 0f;
        bool hasShotPhase = durShot > 0f;
        bool isTwoClipCastPath = hasMidPhase && hasEndPhase && !hasShotPhase;

        float durShotToEvent = isTwoClipCastPath
            ? ((shotEventTime > 0f) ? shotEventTime : durEnd)
            : ((shotEventTime > 0f) ? shotEventTime : durShot);
        r.ShotEventTime = durShotToEvent;

        if (isTwoClipCastPath)
        {
            // Tags J/K/L: CastEnd then MagicShot — filler is the first clip.
            ApplyClientCastSpeeds(s, 2, durMid, durEnd, 0f, durShotToEvent, castStyle, mixCombo);
        }
        else if (hasMidPhase && hasEndPhase && hasShotPhase)
        {
            ApplyClientCastSpeeds(s, 3, durMid, durEnd, durShot, durShotToEvent, castStyle, mixCombo);
        }
        else if (hasMidPhase)
        {
            ApplyClientCastSpeeds(s, 1, durMid, 0f, 0f, durShotToEvent, castStyle, mixCombo);
        }
        else
        {
            r.Logs.Add(new CastTimingLog(true,
                "[CastSync] ANIM.setup no mid clip hit=" + r.HitTime.ToString("F3") +
                " durs=[" + durMid.ToString("F3") + "," + durEnd.ToString("F3") + "," + durShot.ToString("F3") + "]"));
            float timelineDuration = Mathf.Max(0.01f, durMid + durEnd + durShotToEvent);
            float timingScale = timelineDuration / r.AdjustedShootWindowSeconds;
            // Fallback still allows stretch (InitSkillProcess); no freeze-hold.
            s.SpeedMid = timingScale;
            s.SpeedEnd = timingScale;
            s.SpeedShot = timingScale;
            float played = timelineDuration / Mathf.Max(timingScale, 0.0001f);
            r.PhaseWallMidSeconds = played;
            r.PhaseWallEndSeconds = played;
            r.PhaseWallShotSeconds = played;
            r.AnimationShotAtSeconds = played;
            s.ClipCount = 1;
            s.FillerIndex = 0;
            s.Dur0 = durMid;
            s.Play0 = played;
        }

        PinAnimationShotToServerLeave(s);
        r.Speeds = new CastPhaseSpeeds(s.SpeedMid, s.SpeedEnd, s.SpeedShot);
        return r;
    }

    /// <summary>
    /// Align AnimationShotAtSeconds to the server shoot time.
    /// Late → speed up the whole chain. Early → stretch the filler clip (InitSkillProcess).
    /// Never freeze the animator.
    /// </summary>
    private static void PinAnimationShotToServerLeave(State s)
    {
        CastPhaseTiming r = s.Result;
        float target = r.ServerTimeToShoot;
        float current = r.AnimationShotAtSeconds;
        if (target <= 0.01f || current <= 0.01f)
            return;
        if (Mathf.Abs(current - target) < 0.02f)
            return;

        if (current > target)
        {
            float factor = current / target;
            s.SpeedMid *= factor;
            s.SpeedEnd *= factor;
            s.SpeedShot *= factor;
            r.PhaseWallMidSeconds /= factor;
            r.PhaseWallEndSeconds /= factor;
            r.PhaseWallShotSeconds /= factor;
            s.Play0 /= factor;
            s.Play1 /= factor;
            s.Play2 /= factor;
            r.AnimationShotAtSeconds = target;
            r.Logs.Add(new CastTimingLog(false,
                "[CastSync] ANIM.pinShot speedUp current=" + current.ToString("F3") +
                " → target=" + target.ToString("F3") +
                " factor=" + factor.ToString("F3") +
                " speed=[" + s.SpeedMid.ToString("F3") + "," + s.SpeedEnd.ToString("F3") + "," + s.SpeedShot.ToString("F3") + "]"));
            return;
        }

        float deficit = target - current;
        StretchFillerBy(s, deficit);
        r.AnimationShotAtSeconds = target;
        r.Logs.Add(new CastTimingLog(false,
            "[CastSync] ANIM.pinShot stretchFiller +" + deficit.ToString("F3") +
            " current=" + current.ToString("F3") +
            " → target=" + target.ToString("F3") +
            " filler=" + s.FillerIndex +
            " speed=[" + s.SpeedMid.ToString("F3") + "," + s.SpeedEnd.ToString("F3") + "," + s.SpeedShot.ToString("F3") + "]" +
            " walls=[" + r.PhaseWallMidSeconds.ToString("F3") + "," + r.PhaseWallEndSeconds.ToString("F3") + "," + r.PhaseWallShotSeconds.ToString("F3") + "]"));
    }

    /// <summary>
    /// Playback lengths from APawn::InitSkillProcess, checked against SkillTiming.log.
    /// cast_style picks the pad. Three-clip letters stretch the middle clip.
    /// Two-clip and Mix stretch the first. Other clips stay at numFrames/30.
    /// A hit time shorter than that chain zeroes the filler and speeds the rest up.
    /// </summary>
    private static void ApplyClientCastSpeeds(
        State s, int clipCount, float dur0, float dur1, float dur2, float shotEventClipTime, int castStyle, bool mixCombo)
    {
        CastPhaseTiming r = s.Result;
        float pad = PadSeconds(castStyle);
        // Budget the AttackShot notify to leave time when a projectile flight exists;
        // otherwise keep full HitTime (heal / instant magic).
        float roomBase = r.FlightTime > 0.001f ? r.ServerTimeToShoot : r.HitTime;
        float room = Mathf.Max(0.0001f, roomBase - pad);
        float headSlack = ClientChainSlackSeconds;
        float n0 = ClientNativeSeconds(dur0);
        float n1 = ClientNativeSeconds(dur1);
        float n2 = ClientNativeSeconds(dur2);
        float notify = ClientNotifySeconds(shotEventClipTime);
        int filler = clipCount >= 3 && !mixCombo ? 1 : 0;
        int shotIndex = clipCount - 1;

        s.ClipCount = clipCount;
        s.FillerIndex = filler;
        s.Dur0 = dur0;
        s.Dur1 = dur1;
        s.Dur2 = dur2;

        float untilNotify = 0f;
        if (clipCount > 1)
        {
            untilNotify = notify;
            if (0 != filler && 0 < shotIndex)
                untilNotify += n0;
            if (clipCount >= 3 && 1 != filler && 1 < shotIndex)
                untilNotify += n1;
        }

        float fillerInitial = room - (untilNotify + ClientChainSlackSeconds);
        float budget = room - headSlack;
        bool rescale = fillerInitial < 0f && budget > 0.0001f && untilNotify > 0.0001f;
        float scale = rescale ? untilNotify / budget : 1f;

        float play0 = ClipPlaySeconds(0, filler, clipCount, n0, fillerInitial, headSlack, scale, rescale, pad, room);
        float play1 = ClipPlaySeconds(1, filler, clipCount, n1, fillerInitial, headSlack, scale, rescale, pad, room);
        float play2 = ClipPlaySeconds(2, filler, clipCount, n2, fillerInitial, headSlack, scale, rescale, pad, room);
        s.Play0 = play0;
        s.Play1 = play1;
        s.Play2 = play2;

        if (clipCount >= 3)
        {
            s.SpeedMid = SpeedFor(dur0, play0);
            s.SpeedEnd = SpeedFor(dur1, play1);
            s.SpeedShot = SpeedFor(dur2, play2);
        }
        else if (clipCount == 2)
        {
            s.SpeedEnd = SpeedFor(dur0, play0);
            s.SpeedShot = SpeedFor(dur1, play1);
            s.SpeedMid = s.SpeedEnd;
        }
        else
        {
            float one = SpeedFor(dur0, play0);
            s.SpeedMid = one;
            s.SpeedEnd = one;
            s.SpeedShot = one;
        }

        RebuildWallsFromPlays(s);

        float beforeShot = clipCount >= 3 ? play0 + play1 : (clipCount == 2 ? play0 : 0f);
        float shotClipLength = clipCount >= 3 ? dur2 : (clipCount == 2 ? dur1 : dur0);
        float shotPlay = clipCount >= 3 ? play2 : (clipCount == 2 ? play1 : play0);
        float shotSpeed = SpeedFor(shotClipLength, shotPlay);
        float eventWall = shotEventClipTime > 0f
            ? shotEventClipTime / Mathf.Max(shotSpeed, 0.0001f)
            : 0f;
        r.AnimationShotAtSeconds = beforeShot + eventWall;

        r.SetupLogTail =
            " style=" + castStyle +
            " clips=" + clipCount +
            " pad=" + pad.ToString("F2") +
            " filler=" + filler +
            " rescale=" + rescale +
            " hit=" + r.HitTime.ToString("F3") +
            " roomBase=" + roomBase.ToString("F3") +
            " shootWin=" + r.AdjustedShootWindowSeconds.ToString("F3") +
            " flight=" + r.FlightTime.ToString("F3") +
            " play=[" + play0.ToString("F3") + "," + play1.ToString("F3") + "," + play2.ToString("F3") + "]" +
            " speed=[" + s.SpeedMid.ToString("F3") + "," + s.SpeedEnd.ToString("F3") + "," + s.SpeedShot.ToString("F3") + "]" +
            " walls=[" + r.PhaseWallMidSeconds.ToString("F3") + "," + r.PhaseWallEndSeconds.ToString("F3") + "," + r.PhaseWallShotSeconds.ToString("F3") + "]" +
            " animShotAt=" + r.AnimationShotAtSeconds.ToString("F3") +
            " sfxShotAt≈" + r.ServerTimeToShoot.ToString("F3");
    }

    private static void StretchFillerBy(State s, float extraSeconds)
    {
        if (extraSeconds <= 0.0001f || s.ClipCount <= 0)
            return;

        if (s.FillerIndex == 0)
        {
            s.Play0 += extraSeconds;
            s.SpeedMid = SpeedFor(s.Dur0, s.Play0);
            if (s.ClipCount == 2)
                s.SpeedEnd = s.SpeedMid;
            if (s.ClipCount == 1)
            {
                s.SpeedEnd = s.SpeedMid;
                s.SpeedShot = s.SpeedMid;
            }
        }
        else if (s.FillerIndex == 1)
        {
            s.Play1 += extraSeconds;
            s.SpeedEnd = SpeedFor(s.Dur1, s.Play1);
        }
        else if (s.FillerIndex == 2)
        {
            s.Play2 += extraSeconds;
            s.SpeedShot = SpeedFor(s.Dur2, s.Play2);
        }

        RebuildWallsFromPlays(s);
    }

    private static void RebuildWallsFromPlays(State s)
    {
        CastPhaseTiming r = s.Result;
        if (s.ClipCount >= 3)
        {
            r.PhaseWallMidSeconds = s.Play0;
            r.PhaseWallEndSeconds = s.Play0 + s.Play1;
            r.PhaseWallShotSeconds = s.Play0 + s.Play1 + s.Play2;
        }
        else if (s.ClipCount == 2)
        {
            r.PhaseWallMidSeconds = 0f;
            r.PhaseWallEndSeconds = s.Play0;
            r.PhaseWallShotSeconds = s.Play0 + s.Play1;
        }
        else
        {
            r.PhaseWallMidSeconds = 0f;
            r.PhaseWallEndSeconds = s.Play0;
            r.PhaseWallShotSeconds = s.Play0;
        }
    }

    private static float ClipPlaySeconds(
        int index,
        int filler,
        int clipCount,
        float native,
        float fillerInitial,
        float headSlack,
        float scale,
        bool rescale,
        float pad,
        float room)
    {
        if (index >= clipCount || native <= 0f)
            return 0f;

        float play;
        if (index == filler)
        {
            if (rescale)
                play = 0f;
            else if (index == 0)
                play = fillerInitial + headSlack;
            else
                play = fillerInitial;
        }
        else if (index == 0 && clipCount > 1)
        {
            float baseSeconds = native / scale + headSlack;
            bool rewriteFirstClip = pad >= ClientFirstClipFactorSeconds;
            play = rewriteFirstClip
                ? baseSeconds * (1f - ClientFirstClipFactorSeconds / room)
                : baseSeconds;
        }
        else
        {
            play = native / scale;
        }

        return play > 0f ? play : 0f;
    }

    /// <summary>Unity clip length / wall play seconds. Filler may be &lt; ×1 (InitSkillProcess stretch).</summary>
    private static float SpeedFor(float unityLength, float playSeconds)
    {
        if (unityLength <= 0f)
            return 1f;
        if (playSeconds <= 0.0001f)
            return unityLength / 0.0001f;
        return unityLength / playSeconds;
    }

    /// <summary>skillgrp cast_style, stored by the client at pawn+52C.</summary>
    private static float PadSeconds(int castStyle)
    {
        switch (castStyle)
        {
            case 2:
            case 5:
            case 8:
            case 10:
                return 0.4f;
            case 14:
                return 2f;
            case 3:
            case 12:
                return 0f;
            default:
                return 0.15f;
        }
    }

    private static float ClientNativeSeconds(float unityLength)
    {
        if (unityLength <= 0f)
            return 0f;
        return (unityLength * UnityClipFramesPerSecond + 1f) / ClientFramesPerSecond;
    }

    private static float ClientNotifySeconds(float unityEventTime)
    {
        if (unityEventTime <= 0f)
            return 0f;
        return unityEventTime * UnityClipFramesPerSecond / ClientFramesPerSecond;
    }

    private static float GetDurationSafe(IReadOnlyList<float> clipsDurations, int index)
    {
        if (clipsDurations == null || index < 0 || index >= clipsDurations.Count)
            return 0f;
        return Mathf.Max(0f, clipsDurations[index]);
    }
}
