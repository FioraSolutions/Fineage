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

        _castData.SkillId = skillId;
        // A creature whose retail MobSkillAnimgrp row names no body sequence plays no clip, so no AttackShot notify can
        // release its shot visuals: they spawn at once (#2178). Decided here, with the cast timing; written by Setup,
        // the one member writer of MagicCastData.
        _castData.Setup(timing, (this is NpcEntity || this is MonsterEntity) && !HasCreatureSkillSequence(skillId));
        SkillCastSound.OnCastTimingApplied(this, timing);
    }

    bool HasCreatureSkillSequence(int skillId)
    {
        if (Identity == null)
            throw new System.InvalidOperationException(
                "creature " + name + " has no EntityIdentity: cannot resolve the MobSkillAnimgrp row of skill " + skillId);
        return TablePacketServices.MobSkillAnimGrps.NamesBodySequence(Identity.NpcId, skillId, out _);
    }

    public MagicCastData GetMagicCastData()
    {
        return _castData;
    }
}
