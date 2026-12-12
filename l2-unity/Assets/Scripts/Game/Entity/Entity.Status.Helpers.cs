using System;
using UnityEngine;
using static UnityEngine.EventSystems.EventTrigger;

public partial class Entity
{
    public float GetCollissionRadius()
    {
        return VectorUtils.ConvertL2jDistance(_appearance.CollisionRadius);
    }

    public Entity GetTargetEntity()
    {
        if (_target == null)
        {
            _lastTarget = null;
            _cachedTargetEntity = null;
            return null;
        }

        if (_cachedTargetEntity == null || _lastTarget != _target)
        {
            _lastTarget = _target;
            _cachedTargetEntity = _target.GetComponent<Entity>();
        }

        return _cachedTargetEntity;
    }

    public void SetDamage(int damage) 
    {
        _status.SetDamage(damage);
    }

    public void SetSelfHit(Hit hit)
    {
        _selfHit = hit;
    }

    public double CalculateRemainingHp()
    {
        return _status.GetRemainingHp();
    }

    /// <summary>
    /// The only writer of this pawn's <see cref="MagicCastData"/>: the timing of the cast plan
    /// (<see cref="SkillPlanTimingResolver"/>). Applied for every cast, so no stale data of a previous cast survives.
    /// </summary>
    public void ApplyCastTiming(int skillId, SkillPlanTiming timing)
    {
        if (timing == null)
            throw new System.ArgumentNullException(nameof(timing), "cast timing of skill " + skillId);
        if (_castData == null) _castData = new MagicCastData();

        float[] clips = new float[timing.ClipDurations.Count];
        for (int i = 0; i < clips.Length; i++)
            clips[i] = timing.ClipDurations[i];
        _castData.SkillId = skillId;
        _castData.Setup(timing.ServerCastMs, timing.FlightMs, clips, timing.ShotEventSeconds,
            timing.TargetObjectId, timing.CastStyle, timing.MixCombo);
    }

    // RED-PROOF ONLY: the removed parallel timing entry, back.
    public void SetupTotalCastDuration(float serverHitTimeMs, float flightTimeMs, float[] clipsDurations, float shotEventTime)
    {
        if (_castData == null) _castData = new MagicCastData();
        _castData.Setup(serverHitTimeMs, flightTimeMs, clipsDurations, shotEventTime);
    }

    public MagicCastData GetMagicCastData()
    {
        return _castData;
    }
}
