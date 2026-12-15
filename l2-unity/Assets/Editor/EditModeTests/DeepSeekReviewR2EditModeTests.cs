using System;
using NUnit.Framework;
using UnityEngine;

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
    GameObject _effectsGo;

    [OneTimeSetUp]
    public void LoadTables()
    {
        EditModeSkillgrp.Bind();
        MobSkillAnimgrpTable.Instance.Initialize();
        Assert.IsTrue(MobSkillAnimgrpTable.Instance.TryGetSequence(PetNpcId, PetSkillId, out string seq), "precondition: retail row");
        Assert.AreEqual("spatk01", seq);
    }

    [SetUp]
    public void BindExecutor()
    {
        _previousExecutor = SkillExecutorPacketServices.Executor;
        _executorGo = new GameObject("R2SkillExecutor");
        SkillExecutorPacketServices.Bind(_executorGo.AddComponent<SkillExecutor>());
        // #2253: skill 4261 now resolves the wind strike visual (skill.el.1177) through the visual table, so the cast plays
        // its effect before the creature sequence check. Bind the EffectManager the game always has.
        _effectsGo = new GameObject("R2EffectManager");
        GlobalEffectsPacketServices.Bind(effects: _effectsGo.AddComponent<EffectManager>());
    }

    [TearDown]
    public void Destroy()
    {
        if (_creatureGo != null)
            UnityEngine.Object.DestroyImmediate(_creatureGo);
        SkillExecutorPacketServices.Bind(_previousExecutor);
        if (_effectsGo != null)
            UnityEngine.Object.DestroyImmediate(_effectsGo);
        if (_executorGo != null)
            UnityEngine.Object.DestroyImmediate(_executorGo);
        AnimChannel.Clear();
        CastLease.Clear();
    }

    [Test]
    public void Creature_cast_with_a_retail_sequence_and_no_animator_throws_naming_npc_skill_and_sequence()
    {
        _creatureGo = new GameObject("R2CreatureNoAnimator");
        MonsterEntity creature = _creatureGo.AddComponent<MonsterEntity>();
        creature.Identity = new EntityIdentity { Id = ObjectId, NpcId = PetNpcId };
        Assert.IsFalse(creature.HasAnimator(), "precondition: the creature has no Animator");
        // #2253: skill 4261 plays its wind strike visual (parts relative to the collision cylinder), so the creature
        // carries the retail collision cylinder a spawned monster has.
        creature.Appearance = new Appearance { CollisionRadius = 0.3f, CollisionHeight = 1.2f };

        var use = new MagicSkillUseDto();
        use.InitFromNet(ObjectId, 0, PetSkillId, 1, 1000, 1000, 0, 0, 0, 0, 0, 0, 0);

        var entry = new EntityActionSkill(new L2PawnYaw());
        Exception ex = null;
        try
        {
            entry.Enter(creature, use);
        }
        catch (Exception e)
        {
            ex = e;
        }

        Assert.IsNotNull(ex, "a creature without an Animator silently played nothing for its retail sequence");
        Assert.IsInstanceOf<InvalidOperationException>(ex, ex.ToString());
        StringAssert.Contains("npcId=" + PetNpcId, ex.Message);
        StringAssert.Contains("skillId=" + PetSkillId, ex.Message);
        StringAssert.Contains("sequence=[spatk01]", ex.Message);
        StringAssert.Contains("animator=null", ex.Message);
    }
}
