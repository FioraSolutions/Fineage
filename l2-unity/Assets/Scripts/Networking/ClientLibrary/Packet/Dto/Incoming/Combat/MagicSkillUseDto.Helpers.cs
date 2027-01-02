using Fineage.Net.Contract;
using System;
using UnityEngine;

public partial class MagicSkillUseDto : INetworkModel
{
    /// <summary>The one mapping of a wire <see cref="MagicSkillUseNetMsg"/> to the DTO the skill pipeline consumes.</summary>
    public static MagicSkillUseDto FromNet(MagicSkillUseNetMsg use)
    {
        var dto = new MagicSkillUseDto();
        dto.InitFromNet(
            use.CasterObjectId,
            use.TargetObjectId,
            use.SkillId,
            use.SkillLevel,
            use.HitTimeMs,
            use.CastTimeMs,
            use.ReuseDelayMs,
            use.CasterX,
            use.CasterY,
            use.CasterZ,
            use.TargetX,
            use.TargetY,
            use.TargetZ);
        return dto;
    }

    public void InitFromNet(
        int casterObjectId,
        int targetObjectId,
        int skillId,
        int skillLevel,
        int hitTimeMs,
        int castTimeMs,
        int reuseDelayMs,
        int casterX,
        int casterY,
        int casterZ,
        int targetX,
        int targetY,
        int targetZ)
    {
        _attackerObjId = casterObjectId;
        _targetObjId = targetObjectId;
        _skillId = skillId;
        _skilllvl = skillLevel;
        _hittime = hitTimeMs;
        _casttime = castTimeMs;
        _reusedelay = reuseDelayMs;
        // L2 units on the wire (Mobius MagicSkillUse.java:73-75 caster, :86-88 target), Unity metres here: the same conversion Attack uses.
        _attackerPos = VectorUtils.ConvertPosToUnity(new Vector3(casterX, casterY, casterZ));
        _targetPos = VectorUtils.ConvertPosToUnity(new Vector3(targetX, targetY, targetZ));
        SkillgrpTable skillGrps = TablePacketServices.SkillGrps;
        if (skillGrps == null)
            throw new InvalidOperationException(
                "[MagicSkillUse] skillId=" + _skillId + " level=" + _skilllvl +
                " arrived with no skillgrp table bound (TablePacketServices.SkillGrps, " + MagicSkillPresentation.SkillgrpDataPath + ")");
        _skillGrp = skillGrps.GetSkill(_skillId, _skilllvl);
        MagicSkillUseKind kind = MagicSkillPresentation.Classify(
            _skillId, _skilllvl, _skillGrp, out WeaponChargeShot? shot, out ShotUser? shotUser, out InterludePresentationKind presentation);
        if (kind == MagicSkillUseKind.Charge && (shot == null || !Enum.IsDefined(typeof(WeaponChargeShot), shot.Value)))
            throw new InvalidOperationException(
                "[MagicSkillUse] skillId=" + _skillId + " classified as a charge without a defined shot family (" +
                MagicSkillUseKindCatalog.RelativePath + ")");
        if (kind == MagicSkillUseKind.Charge && shotUser == null)
            throw new InvalidOperationException(
                "[MagicSkillUse] skillId=" + _skillId + " classified as a charge without a charge user (" +
                MagicSkillUseKindCatalog.RelativePath + ")");
        _kind = kind;
        _chargeShot = shot;
        if (shotUser != null)
            _chargeUser = shotUser.Value;
        _presentation = presentation;
    }

    /// <summary>
    /// The cast-channel hold this cast opened once (<see cref="MagicSkillPresentation.OpenCast"/> at packet entry, or
    /// <see cref="SkillCastResourceRegistry.Acquire"/> when execution starts without packet prep). The skill run claims and
    /// releases exactly this hold (<see cref="AnimChannel.Claim"/>); default when no channel was opened yet.
    /// </summary>
    public AnimChannel.Handle CastHold { get; private set; }

    /// <summary>True after <see cref="BindCastHold"/> opened the hold for this cast (packet entry or plan-time Acquire).</summary>
    public bool IsCastHoldBound => _castHoldBound;

    /// <summary>Binds the hold opened for this cast. Once per cast: a second bind is a caller bug.</summary>
    public void BindCastHold(AnimChannel.Handle hold)
    {
        RequireCastHoldUnbound();
        _castHoldBound = true;
        CastHold = hold;
    }

    bool _castHoldBound;

    /// <summary>
    /// The one check of "this cast has no hold yet". <see cref="MagicSkillPresentation.OpenCast"/> and
    /// <see cref="SkillCastResourceRegistry.Acquire"/> call it before opening; a duplicate open fails without leaving an
    /// unbound hold current. <see cref="BindCastHold"/> uses it as its own guard.
    /// </summary>
    public void RequireCastHoldUnbound()
    {
        if (_castHoldBound)
            throw new InvalidOperationException(
                "[MagicSkillUse] cast hold bound twice skill=" + SkillId + " objectId=" + AttackerObjId +
                " (one hold per MagicSkillUse: OpenCast at packet entry or Acquire at plan time, never both)");
    }

    /// <summary>Immutable wire snapshot for deferred spawn replay (pool-safe; never queue the live DTO).</summary>
    public MagicSkillUseDto CloneSnapshot()
    {
        Vector3 attackerL2 = VectorUtils.ConvertPosUnityToL2j(_attackerPos);
        Vector3 targetL2 = VectorUtils.ConvertPosUnityToL2j(_targetPos);
        var copy = new MagicSkillUseDto();
        copy.InitFromNet(
            _attackerObjId,
            _targetObjId,
            _skillId,
            _skilllvl,
            _hittime,
            _casttime,
            _reusedelay,
            (int)attackerL2.x,
            (int)attackerL2.y,
            (int)attackerL2.z,
            (int)targetL2.x,
            (int)targetL2.y,
            (int)targetL2.z);
        return copy;
    }

    /// <summary>Shift hit/cast timing so a late replay lands hits at the original wall time.</summary>
    public MagicSkillUseDto CloneWithShiftedTiming(int elapsedMs)
    {
        int elapsed = elapsedMs < 0 ? 0 : elapsedMs;
        int hit = _hittime > 0 ? System.Math.Max(0, _hittime - elapsed) : 0;
        int cast = _casttime > 0 ? System.Math.Max(hit, _casttime - elapsed) : hit;
        Vector3 attackerL2 = VectorUtils.ConvertPosUnityToL2j(_attackerPos);
        Vector3 targetL2 = VectorUtils.ConvertPosUnityToL2j(_targetPos);
        var copy = new MagicSkillUseDto();
        copy.InitFromNet(
            _attackerObjId,
            _targetObjId,
            _skillId,
            _skilllvl,
            hit,
            cast,
            _reusedelay,
            (int)attackerL2.x,
            (int)attackerL2.y,
            (int)attackerL2.z,
            (int)targetL2.x,
            (int)targetL2.y,
            (int)targetL2.z);
        return copy;
    }
}
