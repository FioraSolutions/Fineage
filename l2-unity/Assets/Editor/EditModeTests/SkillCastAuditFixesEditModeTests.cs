using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// EditMode coverage for DeepSeek R1 audit fixes: pending death arming and deferred skill explode SFX.
/// </summary>
public sealed class SkillCastAuditFixesEditModeTests
{
    const int CasterId = 940001;
    const int TargetId = 940002;

    static readonly MethodInfo ArmSkillHitForTargetedCast = typeof(EntityActionSkill).GetMethod(
        "ArmSkillHitForTargetedCast",
        BindingFlags.Static | BindingFlags.NonPublic);

    readonly List<(float delay, Action action)> _delayed = new List<(float, Action)>();
    Action<float, Action> _previousDelayed;
    PlayerEntity _previousLocal;

    GameObject _casterRoot;
    PlayerEntity _caster;
    GameObject _targetRoot;
    NpcEntity _target;

    [SetUp]
    public void SetUp()
    {
        _delayed.Clear();
        _previousDelayed = InterludeSfxBridge.PlayDelayed;
        InterludeSfxBridge.PlayDelayed = (delay, action) => _delayed.Add((delay, action));
        _previousLocal = DomainPacketServices.LocalPlayer;

        _casterRoot = new GameObject("audit-caster");
        _caster = _casterRoot.AddComponent<PlayerEntity>();
        _caster.Identity = new EntityIdentity { Id = CasterId };
        DomainPacketServices.Bind(localPlayer: _caster);

        _targetRoot = new GameObject("audit-target");
        _target = _targetRoot.AddComponent<NpcEntity>();
        _target.Identity = new EntityIdentity { Id = TargetId };
        _target.Status = new Status();
        _target.Status.SetHp(100);
        _caster.ActionSlot.Target = _target;
    }

    [TearDown]
    public void TearDown()
    {
        InterludeSfxBridge.PlayDelayed = _previousDelayed;
        SkillCastSound.EndCast(CasterId);
        DomainPacketServices.Bind(localPlayer: _previousLocal);
        if (_casterRoot != null)
            UnityEngine.Object.DestroyImmediate(_casterRoot);
        if (_targetRoot != null)
            UnityEngine.Object.DestroyImmediate(_targetRoot);
    }

    [OneTimeSetUp]
    public void BindTables() => EditModeSkillgrp.Bind();

    static MagicSkillUseDto Use(int skillId, int hitMs, int targetId)
    {
        var dto = new MagicSkillUseDto();
        dto.InitFromNet(CasterId, targetId, skillId, 1, hitMs, hitMs, 0, 0, 0, 0, 0, 0, 0);
        return dto;
    }

    static void BeginCastSound(Entity caster, MagicSkillUseDto dto)
    {
        // EditMode has skillsoundgrp rows but not streamed audio clips; missing-asset logs are expected.
        LogAssert.Expect(LogType.Error, new Regex(
            "\\[SkillCastSound\\] missing clip .* skill=" + dto.SkillId + " "));
        LogAssert.Expect(LogType.Error, new Regex(
            "\\[SkillCastSound\\] voice missing skillId=" + dto.SkillId + " "));
        SkillCastSound.OnMagicSkillUse(caster, dto);
    }

    [Test]
    public void ArmSkillHitForTargetedCast_skips_dead_target()
    {
        Assert.NotNull(ArmSkillHitForTargetedCast, "ArmSkillHitForTargetedCast must exist");
        MagicSkillUseDto magic = Use(3, 1500, TargetId);

        ArmSkillHitForTargetedCast.Invoke(null, new object[] { _caster, magic, _target });
        Assert.IsTrue(EntityActionPendingDeath.ShouldDefer(_target), "live target arms death deferral");

        EntityActionPendingDeath.Flush(_target);

        _target.Status.SetHp(0);
        Assert.IsTrue(_target.IsDead());

        ArmSkillHitForTargetedCast.Invoke(null, new object[] { _caster, magic, _target });
        Assert.IsFalse(EntityActionPendingDeath.ShouldDefer(_target), "dead target must not be armed");
    }

    [Test]
    public void TryPlayExplode_before_release_defers_until_release_timer()
    {
        MagicSkillUseDto dto = Use(1177, 2500, TargetId);
        BeginCastSound(_caster, dto);
        Assert.GreaterOrEqual(_delayed.Count, 2, "RELEASE and EXPLODE timers");

        Action release = _delayed[0].action;
        Action explode = _delayed[1].action;

        explode();
        Assert.IsTrue(
            SkillCastSound.TryGetPendingExplodeState(CasterId, out bool pending, out bool played) && pending && !played,
            "early explode timer must defer, not drop");

        LogAssert.Expect(LogType.Error, new Regex("\\[SkillCastSound\\] missing clip .* skill=1177 phase=shot"));
        LogAssert.Expect(LogType.Error, new Regex("\\[SkillCastSound\\] voice missing skillId=1177 "));
        LogAssert.Expect(LogType.Error, new Regex("\\[SkillCastSound\\] missing clip .* skill=1177 phase=exp"));
        LogAssert.Expect(LogType.Log, new Regex("\\[CastSync\\] PIPELINE.hit EXPLODE "));
        release();
        Assert.IsTrue(
            SkillCastSound.TryGetPendingExplodeState(CasterId, out pending, out played) && !pending && played,
            "release must flush deferred explode");
    }
}