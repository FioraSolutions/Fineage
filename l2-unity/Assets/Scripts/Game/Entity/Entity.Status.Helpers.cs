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
    public void ApplyCastTiming(int skillId, SkillPlanTiming timing, bool? booksUnifiedCastAnimationContact = null)
    {
        if (timing == null)
            throw new System.ArgumentNullException(nameof(timing), "cast timing of skill " + skillId);

        _castData.SkillId = skillId;
        bool creatureCaster = this is NpcEntity || this is MonsterEntity;
        bool spawnShotVisualsImmediately;
        if (!creatureCaster)
        {
            spawnShotVisualsImmediately = false;
        }
        else if (booksUnifiedCastAnimationContact.HasValue)
        {
            // MobSkillAnimgrp body clips are cosmetic for creature body-less unified plans (#3044): they do not wire
            // CastClip AttackShot into skill composites. Immediate shot spawn is only for instant casts with no server
            // release wall; otherwise shot/_ta parts follow server release + cast-visual flush (#3002).
            bool noServerShootWall = timing.Cast == null || timing.Cast.ServerTimeToShoot <= 0f;
            spawnShotVisualsImmediately =
                !booksUnifiedCastAnimationContact.Value && noServerShootWall;
        }
        else
        {
            // EditMode harnesses that omit the plan flag keep the legacy MobSkillAnimgrp heuristic.
            spawnShotVisualsImmediately = !HasCreatureSkillSequence(skillId);
        }

        _castData.Setup(timing, spawnShotVisualsImmediately);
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
