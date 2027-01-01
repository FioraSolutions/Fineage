using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// DeepSeek review round 2 on step 7 PR B: a creature whose retail MobSkillAnimgrp row names a body sequence, but which has no
/// Animator, cannot play it. Driven through the public skill entry (EntityActionSkill.Enter), no reflection.
/// </summary>
public sealed class DeepSeekReviewR2EditModeTests
{
    const int ObjectId = 910778;
    const int PetNpcId = 14167;   // MobSkillAnimgrp: npc 14167 skill 4261 seq spatk01
    const int PetSkillId = 4261;

    GameObject _creatureGo;
    GameObject _executorGo;
    SkillExecutor _previousExecutor;

    [OneTimeSetUp]
    public void LoadTables()
    {
        EditModeSkillgrp.Bind();
        MobSkillAnimgrpTable.Instance.Initialize();
        Assert.IsTrue(MobSkillAnimgrpTable.Instance.TryGetSequence(PetNpcId, PetSkillId, out string seq), "precondition: retail row");
        Assert.AreEqual("spatk01", seq);
    }

    SkillCastPipeline _pipeline;
    SkillCastPipeline _prevPipeline;
    World _world;
    GameObject _worldGo;

    [SetUp]
    public void BindExecutor()
    {
        _previousExecutor = SkillExecutorPacketServices.Executor;
        _executorGo = new GameObject("R2SkillExecutor");
        SkillExecutorPacketServices.Bind(_executorGo.AddComponent<SkillExecutor>());
        _prevPipeline = typeof(SkillCastPipelinePacketServices).GetField(
            "_pipeline", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)
            ?.GetValue(null) as SkillCastPipeline;
        _pipeline = new SkillCastPipeline(new SkillCastResourceRegistry());
        SkillCastPipelinePacketServices.Bind(_pipeline);
        _worldGo = new GameObject("R2World");
        _world = _worldGo.AddComponent<World>();
        var entities = new WorldEntityRegistry<Entity>();
        typeof(World).GetField("_entities", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            ?.SetValue(_world, entities);
        ControllerPacketServices.Bind(gameWorld: _world);
    }

    [TearDown]
    public void Destroy()
    {
        if (_creatureGo != null)
            UnityEngine.Object.DestroyImmediate(_creatureGo);
        SkillExecutorPacketServices.Bind(_previousExecutor);
        if (_executorGo != null)
            UnityEngine.Object.DestroyImmediate(_executorGo);
        SkillCastPipelinePacketServices.Bind(_prevPipeline);
        _pipeline?.Clear();
        ControllerPacketServices.Bind(gameWorld: null);
        ControllerPacketServices.EditorClearGameWorldBinding();
        if (_worldGo != null)
            UnityEngine.Object.DestroyImmediate(_worldGo);
        AnimChannel.Clear();
        CastLease.Clear();
    }

    [Test]
    public void Creature_cast_with_a_retail_sequence_and_no_animator_logs_once_and_still_executes_cast()
    {
        _creatureGo = new GameObject("R2CreatureNoAnimator");
        MonsterEntity creature = _creatureGo.AddComponent<MonsterEntity>();
        creature.Identity = new EntityIdentity { Id = ObjectId, NpcId = PetNpcId };
        var entities = typeof(World).GetField("_entities", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            ?.GetValue(_world) as WorldEntityRegistry<Entity>;
        entities?.RegisterNpc(ObjectId, creature);
        Assert.IsFalse(creature.HasAnimator(), "precondition: the creature has no Animator");

        var use = new MagicSkillUseDto();
        use.InitFromNet(ObjectId, 0, PetSkillId, 1, 50, 50, 0, 0, 0, 0, 0, 0, 0);

        UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
            "creature MobSkillAnimgrp body sequence unavailable npcId=" + PetNpcId +
            " skillId=" + PetSkillId + " seqName=\\[spatk01\\]"));
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
            "\\[SkillVisual\\] skill=" + PetSkillId + ".*field=spawn_on_target: target entity missing objectId=0"));

        var entry = new EntityActionSkill(new L2PawnYaw());
        Assert.DoesNotThrow(() => entry.Enter(creature, use));
    }

    /// <summary>
    /// #3095 PR A: after a body-less creature cast ends, the channel and lease are released so the mob can cast again.
    /// </summary>
    [UnityTest]
    public IEnumerator Body_less_creature_releases_hold_and_can_cast_again()
    {
        _creatureGo = new GameObject("R2CreatureNoAnimatorTwice");
        MonsterEntity creature = _creatureGo.AddComponent<MonsterEntity>();
        creature.Identity = new EntityIdentity { Id = ObjectId, NpcId = PetNpcId };
        var entities = typeof(World).GetField("_entities", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            ?.GetValue(_world) as WorldEntityRegistry<Entity>;
        entities?.RegisterNpc(ObjectId, creature);

        var use1 = new MagicSkillUseDto();
        use1.InitFromNet(ObjectId, 0, PetSkillId, 1, 50, 50, 0, 0, 0, 0, 0, 0, 0);
        var use2 = new MagicSkillUseDto();
        use2.InitFromNet(ObjectId, 0, PetSkillId, 1, 50, 50, 0, 0, 0, 0, 0, 0, 0);

        var entry = new EntityActionSkill(new L2PawnYaw());

        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
            "creature MobSkillAnimgrp body sequence unavailable npcId=" + PetNpcId +
            " skillId=" + PetSkillId + " seqName=\\[spatk01\\]"));
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
            "\\[SkillVisual\\] skill=" + PetSkillId + ".*field=spawn_on_target: target entity missing objectId=0"));
        entry.Enter(creature, use1);

        float budget = 5f;
        while (budget > 0f && (AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, ObjectId) || CastLease.IsHeldBy(ObjectId)))
        {
            budget -= 0.05f;
            yield return null;
        }

        Assert.IsFalse(AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, ObjectId), "first cast must release the channel");
        Assert.IsFalse(CastLease.IsHeldBy(ObjectId), "first cast must release the cast lease");

        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
            "creature MobSkillAnimgrp body sequence unavailable npcId=" + PetNpcId +
            " skillId=" + PetSkillId + " seqName=\\[spatk01\\]"));
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
            "\\[SkillVisual\\] skill=" + PetSkillId + ".*field=spawn_on_target: target entity missing objectId=0"));
        Assert.DoesNotThrow(() => entry.Enter(creature, use2));
    }
}
