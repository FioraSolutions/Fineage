using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Skill-flow step 7 PR B, DeepSeek review: legal retail states (skill 42 PicItem, a cast without a skillgrp row is not one of
/// them, a pawn without a CharacterController that has its retail collision cylinder) and the shared combo resolution.
/// </summary>
public sealed class DeepSeekReviewEditModeTests
{
    const int ObjectId = 910777;
    const int SweepSkill = 42; // skillgrp animation M -> AnimationCombo "PicItem"

    readonly List<GameObject> _objects = new List<GameObject>();

    [OneTimeSetUp]
    public void LoadSkillgrp() => EditModeSkillgrp.Bind();

    [TearDown]
    public void Destroy()
    {
        foreach (GameObject go in _objects)
            if (go != null)
                UnityEngine.Object.DestroyImmediate(go);
        _objects.Clear();
        AnimChannel.Clear();
        CastLease.Clear();
    }

    GameObject NewObject(string name)
    {
        var go = new GameObject(name);
        _objects.Add(go);
        return go;
    }

    static MagicSkillUseDto Use(int skillId)
    {
        var use = new MagicSkillUseDto();
        use.InitFromNet(ObjectId, 0, skillId, 1, 1000, 1000, 0, 0, 0, 0, 0, 0, 0);
        return use;
    }

    static SkillBodyProfile DualFighter() =>
        new SkillBodyProfile(new EntityHandle(ObjectId, 1), "MFighter", "dual", _ => true, _ => null, new SkillAnimationMissLog(new UnityConsoleMissSink()));

    /// <summary>P1.2: Sweep (42) authors the PicItem gesture; its physical plan plays that clip on the cast graph, one phase.</summary>
    [Test]
    public void Sweep_PicItem_combo_is_planned_as_its_own_cast_clip_not_refused()
    {
        AnimationCombo combo = EditModeSkillgrp.Bind().GetAnimComboBySkillId(SweepSkill, 1);
        CollectionAssert.AreEqual(new[] { "PicItem" }, Array.FindAll(combo.GetAnimCycle(), e => !string.IsNullOrWhiteSpace(e) && e != "none"));

        SkillExecutionPlan plan = SkillExecutionPlanResolver.Build(new SkillPlanRequest(
            SweepSkill, 1, SkillPlanKind.Physical, combo.GetAnimCycle(),
            _ => new SkillPlanTiming(0, 0f, SkillPlanPhaseLength.Clips(Array.Empty<float>()), 0f, 1, false, 0, 60000), DualFighter));

        Assert.AreEqual(1, plan.Phases.Count);
        Assert.AreEqual(SkillPlanPlayback.CastOverride, plan.Phases[0].Playback);
        Assert.AreEqual("PicItem", plan.Phases[0].OverrideClip);
        Assert.AreEqual("CastEnd", plan.Phases[0].Trigger);
    }

    /// <summary>P1.5: a cast whose MagicSkillUse carries no skillgrp row is a data error named with the skill, not "no body animation".</summary>
    [Test]
    public void Cast_without_a_skillgrp_row_throws_with_the_skill_instead_of_an_empty_plan()
    {
        var noRow = new MagicSkillUseDto();
        Assert.IsNull(noRow.SkillGrp, "precondition: not bound from the network");

        PlayerEntity caster = NewObject("NoRowCaster").AddComponent<PlayerEntity>();
        caster.Identity = new EntityIdentity { Id = ObjectId };

        var ex = Assert.Throws<InvalidOperationException>(() =>
            EntityActionSkill.ExecutePlayerCast(caster, noRow, null, "test"));
        StringAssert.Contains("has no skillgrp row", ex.Message);
        StringAssert.Contains("Skillgrp_Interlude.txt", ex.Message);
    }

    /// <summary>P1.4: a pawn without a CharacterController still has its retail collision cylinder in its Appearance.</summary>
    [Test]
    public void Pawn_without_a_controller_uses_its_appearance_collision_cylinder()
    {
        GameObject pawn = NewObject("no-cc-appearance");
        MonsterEntity entity = pawn.AddComponent<MonsterEntity>();
        entity.Appearance = new Appearance { CollisionRadius = 0.3f, CollisionHeight = 1.2f };
        Assert.IsNull(pawn.GetComponent<CharacterController>(), "precondition: no controller");

        Assert.IsTrue(DefaultEffectAttachmentResolver.TryGetCylinderCenterDelta(
            entity, pawn.transform, EffectAttachmentPoint.CasterRoot, out Vector3 root));
        Assert.AreEqual(1.2f, root.y, 0.001f, "root anchor -> retail cylinder center is the collision height (the half-height)");

        Assert.IsTrue(DefaultEffectAttachmentResolver.TryGetCylinderCenterDelta(
            entity, pawn.transform, EffectAttachmentPoint.TargetCenter, out Vector3 center));
        Assert.AreEqual(0f, center.magnitude, 0.001f, "TargetCenter anchors on the retail cylinder center");
        Assert.AreEqual(1.2f, RetailPawnCylinder.CenterWorld(pawn.transform, 1.2f).y, 0.001f, "mid-body center is feet + collision half-height");
    }
}
