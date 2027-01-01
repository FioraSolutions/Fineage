using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// EditMode coverage for DeepSeek R1 audit fixes: projectile-only death deferral and deferred skill explode SFX.
/// </summary>
public sealed class SkillCastAuditFixesEditModeTests
{
    const int CasterId = 940001;
    const int TargetId = 940002;

    readonly List<(float delay, Action action)> _delayed = new List<(float, Action)>();
    Action<float, Action> _previousDelayed;
    Action<float, Action> _previousDelayedScaled;
    PlayerEntity _previousLocal;

    GameObject _casterRoot;
    PlayerEntity _caster;
    GameObject _targetRoot;
    NpcEntity _target;

    [SetUp]
    public void SetUp()
    {
        _delayed.Clear();
        EditModeCastSoundScheduleHarness.WireDelayedCapture(_delayed, out _previousDelayedScaled, out _previousDelayed);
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
        EditModeCastSoundScheduleHarness.RestoreDelayedCapture(_previousDelayedScaled, _previousDelayed);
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
        if (caster is PlayerEntity player)
            EditModeWindStrike1177Voice.ConfigureHumanMageCaster(player);
        Func<string, AudioClip> previousLoad = InterludeSfxBridge.LoadClip;
        InterludeSfxBridge.LoadClip = path =>
            path != null && path.Contains("SkillVoice") ? AudioClip.Create("voice-stub", 100, 1, 1000, false) : previousLoad(path);
        try
        {
            EditModeWindStrike1177Voice.ExpectCastVoiceFromGrp(dto.SkillId);
            SkillCastSound.OnMagicSkillUse(caster, dto);
            if (caster is Entity entity)
                EditModeCastSoundScheduleHarness.ApplyPlanTimingForDto(entity, dto);
            int gen = SkillCastSound.ScheduleGenerationForTests(CasterId);
            SkillCastEndLedger.BindPipelineCast(CasterId, (ulong)gen, dto.SkillId);
        }
        finally
        {
            InterludeSfxBridge.LoadClip = previousLoad;
        }
    }

    [Test]
    public void Targeted_cast_never_defers_death_without_inbound_projectile_live_or_dead()
    {
        // The unified skill-hit flow has no per-cast arming timer: Die is deferred only while a projectile the client
        // really spawned is still flying at the entity (EntityActionPendingDeath.ShouldDefer -> HasInboundToward).
        Assert.IsNull(typeof(EntityActionPendingDeath).GetMethod("ArmSkillHit"), "cast-time death arming must stay removed");
        MagicSkillUseDto magic = Use(3, 1500, TargetId);
        Assert.AreEqual(TargetId, magic.TargetId);

        Assert.IsFalse(EntityActionPendingDeath.ShouldDefer(_target), "live target without projectile must not defer");
        Assert.IsFalse(EntityActionPendingDeath.HasQueued(_target));

        _target.Status.SetHp(0);
        Assert.IsTrue(_target.IsDead());

        Assert.IsFalse(EntityActionPendingDeath.ShouldDefer(_target), "dead target must not defer");
        EntityActionPendingDeath.Flush(_target);
        Assert.IsFalse(EntityActionPendingDeath.HasQueued(_target), "dead target must not hold a queued death");
    }

    [Test]
    public void TryPlayExplode_before_release_defers_until_release_timer()
    {
        AudioClip voiceStub = AudioClip.Create("audit-voice-stub", 100, 1, 1000, false);
        Func<string, AudioClip> previousLoad = InterludeSfxBridge.LoadClip;
        InterludeSfxBridge.LoadClip = path =>
            path != null && path.Contains("SkillVoice") ? voiceStub : previousLoad(path);
        try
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
            LogAssert.Expect(LogType.Log, new Regex("\\[CastSync\\] VOICE play=M_HMagician_Shot"));
            LogAssert.Expect(LogType.Error, new Regex("\\[SkillCastSound\\] missing clip .* skill=1177 phase=exp"));
            LogAssert.Expect(LogType.Log, new Regex("\\[CastSync\\] PIPELINE.hit EXPLODE "));
            release();
            Assert.IsTrue(
                SkillCastSound.TryGetPendingExplodeState(CasterId, out pending, out played) && !pending && played,
                "release must flush deferred explode");
        }
        finally
        {
            InterludeSfxBridge.LoadClip = previousLoad;
        }
    }
}