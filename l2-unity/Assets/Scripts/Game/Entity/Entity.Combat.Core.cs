using System;
using UnityEngine;
using static UnityEngine.EventSystems.EventTrigger;

public partial class Entity
{
    public void ApplyDamage(int damage, bool criticalHit) {
        if(_status.GetHp() <= 0) {
            // Debug.LogWarning("Trying to apply damage to a dead entity");
            return;
        }

        _status.SetHp(Mathf.Max((float)_status.GetHp() - damage, 0));

        // Damage applied locally (no Attack packet) goes through the same pipeline as a packet hit.
        CombatPipelineRuntime.Pipeline.OnHit(
            null, 0, this, CombatPipelineRuntime.IdOf(this), 0,
            new CombatHitFlags(criticalHit, false, false, false), damage);

        if(_status.GetHp() <= 0) {
            OnDeath();
        }
    }

    protected virtual void EquipAllWeapons() {
        if(_gear == null) {
            // Debug.LogWarning("Gear script is not attached to entity");
            return;
        }
        _gear.SyncEquippedWeapons(_appearance.RHand, _appearance.LHand);
    }

    public void InflictAttack(AttackType attackType) {
    }

    protected virtual void OnDeath() {
        if(_networkAnimationReceive != null) {
            _networkAnimationReceive.enabled = false;
        }
    }

    /// <summary>
    /// Reaction animation of a hit (shield block pose). Sound is not played here: the combat pipeline owns it.
    /// </summary>
    public void PlayHitReaction(bool criticalHit = false, bool shielded = false)
    {
        if (shielded)
            CombatShieldBlockPresentation.TryPlayBlockAnimation(this);
    }

    public virtual void OnStopMoving() {}

    public virtual void OnStartMoving(bool walking) {}

    public virtual float UpdatePAtkSpeed(int pAtkSpd) {
        _stats.PAtkSpd = pAtkSpd;
        //float convert =  StatsConverterPacketServices.Converter.ConvertStat(Stat.PHYS_ATTACK_SPEED, pAtkSpd);
        return  StatsConverterPacketServices.Converter.ConvertStat(Stat.SPEED, pAtkSpd);
    }

    public virtual float UpdateMAtkSpeed(int mAtkSpd) {
        _stats.MAtkSpd = mAtkSpd;
        return StatsConverterPacketServices.Converter.ConvertStat(Stat.MAGIC_ATTACK_SPEED, mAtkSpd);
    }

    public void UpdateNpcPAtkSpd(int pAtkSpd)
    {
        if (pAtkSpd == 0) return;
        float timeAtck = CalcBaseParam.CalculateTimeL2j(pAtkSpd);
        float speedAnim = CalcBaseParam.GetAnimatedSpeed(pAtkSpd, timeAtck);
        _networkAnimationReceive.SetPAtkSpd(speedAnim);
    }

    public void UpdateNpcMAtkSpd(int mAtkSpd)
    {
        if (mAtkSpd == 0 || _networkAnimationReceive == null)
            return;
        float converted = StatsConverterPacketServices.Converter.ConvertStat(Stat.MAGIC_ATTACK_SPEED, mAtkSpd);
        _networkAnimationReceive.SetMAtkSpd(converted);
    }

    /// <summary>Magic-skill body rows that use the atk01 state (patkspd float) still time from MAtkSpd (#3027).</summary>
    public void UpdateNpcMagicCastPatkSpdMirror(int mAtkSpd)
    {
        if (mAtkSpd == 0 || _networkAnimationReceive == null)
            return;
        float converted = StatsConverterPacketServices.Converter.ConvertStat(Stat.MAGIC_ATTACK_SPEED, mAtkSpd);
        _networkAnimationReceive.SetPAtkSpd(converted);
    }

    public void UpdateNpcWalkSpd(float walkSpeed)
    {
        if (walkSpeed > 0.001f)
            _stats.WalkRealSpeed = walkSpeed;
        UpdateWalkSpeed(walkSpeed);
        RefreshLocomotionAnimRates();
    }
}
