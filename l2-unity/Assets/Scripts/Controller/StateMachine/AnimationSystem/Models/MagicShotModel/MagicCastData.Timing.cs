using UnityEngine;

public partial class MagicCastData
{
    /// <summary>
    /// Fills this cast from the plan's timing. The client timing (shoot window, walls, AttackShot moment) is derived
    /// once, with the plan (<see cref="CastPhaseTimingMath"/>, <see cref="SkillPlanTiming.Cast"/>); this only stores it.
    /// The phase animator speeds are not stored here: they live in the plan phases and are read from the run (#2178).
    /// </summary>
    public void Setup(SkillPlanTiming timing)
    {
        if (timing == null)
            throw new System.ArgumentNullException(nameof(timing), "cast timing of skill " + SkillId);
        CastPhaseTiming cast = timing.Cast;

        StartTime = Time.time;
        HitTime = cast.HitTime;
        FlightTime = cast.FlightTime;
        TargetObjectId = timing.TargetObjectId;
        SpawnShotVisualsImmediately = false;
        _spatkPhase = 0;

        serverTimeToShoot = cast.ServerTimeToShoot;
        AnimatorWallPenaltySeconds = cast.AnimatorWallPenaltySeconds;
        AdjustedShootWindowSeconds = cast.AdjustedShootWindowSeconds;
        DurMid = cast.DurMid;
        DurEnd = cast.DurEnd;
        DurShot = cast.DurShot;
        shotEventTime = cast.ShotEventTime;
        AnimationShotAtSeconds = cast.AnimationShotAtSeconds;
        PhaseWallMidSeconds = cast.PhaseWallMidSeconds;
        PhaseWallEndSeconds = cast.PhaseWallEndSeconds;
        PhaseWallShotSeconds = cast.PhaseWallShotSeconds;

        // The math is pure; what it wants said is said here, once per applied cast, as before.
        foreach (CastTimingLog line in cast.Logs)
        {
            if (line.Warning)
                Debug.LogWarning(line.Text);
        }
        if (cast.SetupLogTail != null)
            Debug.Log("[CastSync] ANIM.setup skill=" + SkillId + cast.SetupLogTail);
        foreach (CastTimingLog line in cast.Logs)
        {
            if (!line.Warning)
                Debug.Log(line.Text);
        }
    }

    public float GetPhaseEndWallSeconds(int stateIndex)
    {
        if (stateIndex == 0) return PhaseWallMidSeconds;
        if (stateIndex == 1) return PhaseWallEndSeconds;
        if (stateIndex == 2) return PhaseWallShotSeconds;
        return 0f;
    }

    public float GetShotTimeNormalize()
    {
        return Mathf.Max(0, serverTimeToShoot / HitTime);
    }
}
