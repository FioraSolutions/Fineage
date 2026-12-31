using UnityEngine;

public partial class MagicSkillUseDto : INetworkModel
{
    private int _attackerObjId;
    private int _targetObjId;
    private Vector3 _attackerPos;
    private Vector3 _targetPos;
    private Skillgrp _skillGrp;


    private int _skillId;
    private int _skilllvl;
    private int _hittime;
    private int _casttime;
    private int _reusedelay;
    private Entity attacker;

    public Entity EntityAttacker { get => attacker; }
    public int SkillId { get => _skillId; }

    public int SkillLvl { get => _skilllvl; }

    /// <summary>The hit moment (scaled skill hitTime): the plan's hit phase and the impact are scheduled on it.</summary>
    public int HitTime { get => _hittime; }

    /// <summary>
    /// The whole cast, Mobius <c>skillTime</c> = hit + cool, cast-speed scaled (<c>Creature.java:1809-1815</c>, sent in
    /// <c>MagicSkillUse</c> :1943). The cast lease (move lock) and the cast bar run on it (<c>SetupGauge(BLUE, skillTime)</c>
    /// :1994), never on <see cref="HitTime"/>, which ends before the aftercast.
    /// </summary>
    public int CastTime { get => _casttime; }

    public int Reusedelay { get => _reusedelay; }

    public int AttackerObjId { get => _attackerObjId; }

    public int TargetId { get => _targetObjId; }

    public Vector3 AttackerPos { get => _attackerPos; }
    public Vector3 TargetPos { get => _targetPos; }

    public Skillgrp SkillGrp { get => _skillGrp; }

    /// <summary>What this MagicSkillUse is (charge, potion, celebration, toggle or a cast), classified once from data (skill-flow step 6).</summary>
    MagicSkillUseKind _kind;
    WeaponChargeShot? _chargeShot;
    ShotUser _chargeUser;
    InterludePresentationKind _presentation;

    /// <summary>What this MagicSkillUse is, classified once by <see cref="MagicSkillPresentation.Classify"/> in InitFromNet;
    /// reading it from a DTO nobody initialised throws.</summary>
    public MagicSkillUseKind Kind
    {
        get
        {
            if (_kind == MagicSkillUseKind.Unclassified)
                throw new System.InvalidOperationException(
                    "[MagicSkillUse] skillId=" + _skillId + " level=" + _skilllvl + " read before InitFromNet classified it");
            return _kind;
        }
    }

    /// <summary>Soulshot / spiritshot / blessed spiritshot, resolved together with <see cref="Kind"/>; throws unless Kind is Charge.</summary>
    public WeaponChargeShot ChargeShot
    {
        get
        {
            if (Kind != MagicSkillUseKind.Charge || _chargeShot == null)
                throw new System.InvalidOperationException(
                    "[MagicSkillUse] skillId=" + _skillId + " is " + Kind + ", it has no weapon charge shot");
            return _chargeShot.Value;
        }
    }

    /// <summary>Player weapon vs beast (pet/servitor) charge; throws unless <see cref="Kind"/> is Charge.</summary>
    public ShotUser ChargeUser
    {
        get
        {
            if (Kind != MagicSkillUseKind.Charge)
                throw new System.InvalidOperationException(
                    "[MagicSkillUse] skillId=" + _skillId + " is " + Kind + ", it has no weapon charge user");
            return _chargeUser;
        }
    }

    /// <summary>The celebration pipeline, resolved together with <see cref="Kind"/>; throws unless Kind is Presentation.</summary>
    public InterludePresentationKind PresentationKind
    {
        get
        {
            if (Kind != MagicSkillUseKind.Presentation)
                throw new System.InvalidOperationException(
                    "[MagicSkillUse] skillId=" + _skillId + " is " + Kind + ", it has no packet presentation");
            return _presentation;
        }
    }

    



}
