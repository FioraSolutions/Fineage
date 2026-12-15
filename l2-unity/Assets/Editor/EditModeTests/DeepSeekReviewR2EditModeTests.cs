using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// DeepSeek review round 2 on step 7 PR B: a creature whose retail MobSkillAnimgrp row names a body sequence must not
/// silently play nothing when the creature has no Animator or the animation wiring is missing; it throws with npc, skill and sequence.
/// </summary>
public sealed class DeepSeekReviewR2EditModeTests
{
    const int ObjectId = 910778;
    const int PetNpcId = 14167;   // MobSkillAnimgrp: npc 14167 skill 4261 seq spatk01
    const int PetSkillId = 4261;

    GameObject _root;

    [OneTimeSetUp]
    public void LoadTables()
    {
        EditModeSkillgrp.Bind();
        MobSkillAnimgrpTable.Instance.Initialize();
        Assert.IsTrue(MobSkillAnimgrpTable.Instance.TryGetSequence(PetNpcId, PetSkillId, out string seq), "precondition: retail row");
        Assert.AreEqual("spatk01", seq);
    }

    [TearDown]
    public void Destroy()
    {
        if (_root != null)
            UnityEngine.Object.DestroyImmediate(_root);
        AnimChannel.Clear();
        CastLease.Clear();
    }

    MonsterEntity NewCreatureWithoutAnimator()
    {
        _root = new GameObject("R2Creature");
        MonsterEntity creature = _root.AddComponent<MonsterEntity>();
        creature.Identity = new EntityIdentity { Id = ObjectId, NpcId = PetNpcId };
        Assert.IsNull(_root.GetComponentInChildren<Animator>(true), "precondition: no Animator");
        return creature;
    }

    static MagicSkillUseDto Use(int skillId)
    {
        var use = new MagicSkillUseDto();
        use.InitFromNet(ObjectId, 0, skillId, 1, 1000, 1000, 0, 0, 0, 0, 0, 0, 0);
        return use;
    }

    /// <summary>Round 2 point 1: the sequence check on a creature without an Animator throws instead of returning.</summary>
    [Test]
    public void Creature_sequence_check_without_an_animator_throws_naming_npc_skill_and_sequence()
    {
        MonsterEntity creature = NewCreatureWithoutAnimator();
        MethodInfo check = typeof(EntityActionSkill).GetMethod(
            "RequireCreatureSkillSequence", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.IsNotNull(check, "RequireCreatureSkillSequence");

        var thrown = Assert.Throws<TargetInvocationException>(
            () => check.Invoke(null, new object[] { creature, PetNpcId, PetSkillId, "spatk01" }));
        var ex = thrown.InnerException as InvalidOperationException;
        Assert.IsNotNull(ex, "InvalidOperationException, got " + thrown.InnerException);
        StringAssert.Contains("npcId=" + PetNpcId, ex.Message);
        StringAssert.Contains("skillId=" + PetSkillId, ex.Message);
        StringAssert.Contains("sequence=[spatk01]", ex.Message);
        StringAssert.Contains("animator=null", ex.Message);
    }

    /// <summary>Round 2 point 2: a creature cast whose retail row names a sequence, with no animation manager, throws (wiring).</summary>
    [Test]
    public void Creature_cast_with_a_sequence_and_no_animation_manager_throws_instead_of_playing_nothing()
    {
        MonsterEntity creature = NewCreatureWithoutAnimator();
        MethodInfo execute = typeof(EntityActionSkill).GetMethod(
            "ExecuteCreatureSkill", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.IsNotNull(execute, "ExecuteCreatureSkill");
        Assert.IsNull(ControllerPacketServices.Animations, "precondition: no animation manager in EditMode");

        Exception inner = null;
        try
        {
            execute.Invoke(null, new object[] { creature, Use(PetSkillId), null });
        }
        catch (TargetInvocationException tie)
        {
            inner = tie.InnerException;
        }
        catch (Exception e)
        {
            inner = e;
        }

        Assert.IsNotNull(inner, "the creature sequence was silently not played");
        var ex = inner as InvalidOperationException;
        Assert.IsNotNull(ex, "InvalidOperationException, got " + inner);
        StringAssert.Contains("skillId=" + PetSkillId, ex.Message);
        StringAssert.Contains("sequence=[spatk01]", ex.Message);
    }
}
