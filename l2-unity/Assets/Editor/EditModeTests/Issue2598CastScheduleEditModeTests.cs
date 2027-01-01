using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #2598 Sonic Focus: superseded PlayAfter schedules must not fire RELEASE for a newer cast.
/// </summary>
public sealed class Issue2598CastScheduleEditModeTests
{
    readonly List<(float delay, Action action)> _delayed = new List<(float, Action)>();
    Action<float, Action> _previousDelayed;
    Action<float, Action> _previousDelayedScaled;

    GameObject _root;
    PlayerEntity _caster;

    [OneTimeSetUp]
    public void BindProductionTables()
    {
        EditModeSkillgrp.Bind();
        TablePacketServices.SkillNames.Initialize();
    }

    [SetUp]
    public void SetUp()
    {
        _delayed.Clear();
        EditModeCastSoundScheduleHarness.WireDelayedCapture(_delayed, out _previousDelayedScaled, out _previousDelayed);

        _root = new GameObject("caster");
        _caster = _root.AddComponent<PlayerEntity>();
        _caster.Identity = new EntityIdentity { Id = 42 };
        _caster.transform.position = Vector3.zero;
    }

    [TearDown]
    public void TearDown()
    {
        EditModeCastSoundScheduleHarness.RestoreDelayedCapture(_previousDelayedScaled, _previousDelayed);
        SkillCastSound.EndCast(42);
        if (_root != null)
            UnityEngine.Object.DestroyImmediate(_root);
    }

    static MagicSkillUseDto Use(int skillId, int hitMs)
    {
        var dto = new MagicSkillUseDto();
        dto.InitFromNet(42, 99, skillId, 1, hitMs, hitMs, 0, 0, 0, 0, 0, 0, 0);
        return dto;
    }

    static void BeginCastSound(Entity caster, MagicSkillUseDto dto)
    {
        // EditMode has skillsoundgrp rows but not streamed audio clips; missing-asset logs are expected.
        LogAssert.Expect(LogType.Error, new Regex(
            "\\[SkillCastSound\\] missing clip .* skill=" + dto.SkillId + " "));
        SkillCastSound.OnMagicSkillUse(caster, dto);
        if (caster is Entity entity)
            EditModeCastSoundScheduleHarness.ApplyPlanTimingForDto(entity, dto);
    }

    [Test]
    public void Recast_invalidates_stale_release_timer()
    {
        BeginCastSound(_caster, Use(8, 756));
        Assert.GreaterOrEqual(_delayed.Count, 1, "RELEASE timer scheduled");
        int countAfterFirst = _delayed.Count;
        (float firstDelay, Action firstRelease) = _delayed[0];

        BeginCastSound(_caster, Use(8, 900));
        Assert.Greater(_delayed.Count, countAfterFirst, "second cast schedules its own timers");

        bool threw = false;
        try
        {
            firstRelease();
        }
        catch (Exception)
        {
            threw = true;
        }

        Assert.IsFalse(threw, "stale callback must no-op");
        Assert.Greater(firstDelay, 0.5f, "precondition: first cast had a delayed release");
    }

    [Test]
    public void EndCast_invalidates_pending_release()
    {
        BeginCastSound(_caster, Use(7, 1596));
        Action release = _delayed[0].action;
        SkillCastSound.EndCast(42);
        release();
        // PlayRelease without pending is a no-op for shot flags; must not throw.
    }

    [Test]
    public void World_hit_point_relative_cylinder_uses_target_center_delta()
    {
        var pawn = new GameObject("gremlin_like");
        MonsterEntity gremlin = pawn.AddComponent<MonsterEntity>();
        gremlin.Identity = new EntityIdentity { EntityType = EntityType.Monster };
        gremlin.Appearance = new Appearance { CollisionRadius = 0.25f, CollisionHeight = 0.5f };
        CharacterController cc = pawn.AddComponent<CharacterController>();
        cc.height = 1f;
        cc.radius = 0.25f;
        cc.center = new Vector3(0f, 0.5f, 0f);

        try
        {
            Assert.IsTrue(DefaultEffectAttachmentResolver.TryGetCylinderCenterDelta(
                null, pawn.transform, EffectAttachmentPoint.WorldHitPoint, out Vector3 delta));
            Assert.AreEqual(0f, delta.magnitude, 0.02f,
                "body center matches cylinder center for a centered capsule");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(pawn);
        }
    }

    [Test]
    public void Gremlin_appearance_only_cylinder_supports_skill_visual_relative_offset()
    {
        var pawn = new GameObject("gremlin_m00");
        var entity = pawn.AddComponent<NpcEntity>();
        entity.Appearance = new Appearance { CollisionRadius = 0.2f, CollisionHeight = 1f };

        try
        {
            Assert.IsTrue(DefaultEffectAttachmentResolver.TryGetCylinderCenterDelta(
                entity, pawn.transform, EffectAttachmentPoint.WorldHitPoint, out _));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(pawn);
        }
    }

    [Test]
    public void Initialize_disposes_cast_graph_OnSpawnActivated_rebuilds()
    {
        var body = _root.AddComponent<BaseAnimationController>();
        var animator = _root.AddComponent<Animator>();
        animator.runtimeAnimatorController = Resources.Load<RuntimeAnimatorController>(
            "Data/Animations/Fighter/MFighter/MFighter");
        if (animator.runtimeAnimatorController == null)
        {
            Assert.Ignore("MFighter animator not in tree");
            return;
        }

        MotionGraphAvatar.Ensure(animator);
        body.Initialize();
        body.OnSpawnActivated();
        body.TryPlayOneShot(Resources.Load<AnimationClip>(
            "Data/Animations/Fighter/MFighter/Clips/MFighter_m000_b.ao_wait_Hand_MFighter"));
        Assert.IsTrue(body.IsMotionGraphBound, "precondition: cast graph built");

        body.Initialize();
        Assert.IsFalse(body.IsMotionGraphBound, "Initialize disposes cast graph for pool rebind");

        body.OnSpawnActivated();
        Assert.IsTrue(body.IsMotionGraphBound, "OnSpawnActivated rebuilds cast graph");
    }
}