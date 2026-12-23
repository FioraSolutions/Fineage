using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2731: Petrification / HOLD_2 / Raid Curse must freeze animator playback and resist locomotion speed writes until cleared.
/// </summary>
public sealed class PetrificationAnimFreeze2731EditModeTests
{
    readonly List<Object> _cleanup = new List<Object>();

    [TearDown]
    public void TearDown()
    {
        AbnormalAnimFreezeGate.ClearAll();
        for (int i = _cleanup.Count - 1; i >= 0; i--)
        {
            if (_cleanup[i] != null)
                Object.DestroyImmediate(_cleanup[i]);
        }
        _cleanup.Clear();
    }

    GameObject Track(GameObject go)
    {
        _cleanup.Add(go);
        return go;
    }

    [Test]
    public void ResolveFlags_maps_raid_curse_hold2_and_skill_4515_to_petrify()
    {
        var hold2 = new List<EffectHolder>
        {
            new EffectHolder(4515, 1, 30, "HOLD_2", ""),
        };
        AbnormalAveFlags flags = AbnormalVisualCatalog.ResolveFlags(hold2);
        Assert.AreEqual(AbnormalAveFlags.FleshStone, flags);
        Assert.AreEqual(AbnormalPoseKind.Petrify, AbnormalVisualCatalog.ResolvePose(flags));

        var legacyIdOnly = new List<EffectHolder> { new EffectHolder(4515, 1, 30) };
        Assert.AreEqual(AbnormalAveFlags.FleshStone, AbnormalVisualCatalog.ResolveFlags(legacyIdOnly));
    }

    [Test]
    public void Petrify_freeze_resists_locomotion_speed_restore_until_effect_cleared()
    {
        GameObject pawn = Track(new GameObject("Hero_2731"));
        Entity entity = pawn.AddComponent<Entity>();
        Animator animator = pawn.AddComponent<Animator>();
        AnimPlayback.SetAnimatorSpeed(animator, 1f);

        entity.ReplaceTargetEffects(new List<EffectHolder>
        {
            new EffectHolder(4515, 1, 60, "HOLD_2", "FLESH_STONE"),
        });

        EntityAbnormalVisuals visuals = pawn.GetComponent<EntityAbnormalVisuals>();
        Assert.IsNotNull(visuals);
        Assert.AreEqual(AbnormalPoseKind.Petrify, visuals.ActivePose);
        Assert.IsTrue(visuals.IsAnimFrozen);
        Assert.AreEqual(0f, animator.speed, 0.0001f);

        AnimPlayback.SetAnimatorSpeed(animator, 1.25f);
        Assert.AreEqual(0f, animator.speed, 0.0001f);
        Assert.IsTrue(AbnormalAnimFreezeGate.IsFrozen(animator));

        visuals.SyncNow();
        Assert.AreEqual(0f, animator.speed, 0.0001f);

        entity.ReplaceTargetEffects(new List<EffectHolder>());
        Assert.AreEqual(AbnormalPoseKind.None, visuals.ActivePose);
        Assert.IsFalse(visuals.IsAnimFrozen);
        Assert.IsFalse(AbnormalAnimFreezeGate.IsFrozen(animator));
        AnimPlayback.SetAnimatorSpeed(animator, 1f);
        Assert.AreEqual(1f, animator.speed, 0.0001f);
    }

    [Test]
    public void Pool_reuse_clears_freeze_gate_and_animator_speed()
    {
        GameObject pawn = Track(new GameObject("Pooled_2731"));
        Entity entity = pawn.AddComponent<Entity>();
        Animator animator = pawn.AddComponent<Animator>();
        AnimPlayback.SetAnimatorSpeed(animator, 1f);

        entity.ReplaceTargetEffects(new List<EffectHolder>
        {
            new EffectHolder(1170, 1, 10, "PARALYZE", "FLESH_STONE"),
        });
        Assert.IsTrue(pawn.GetComponent<EntityAbnormalVisuals>().IsAnimFrozen);

        entity.ClearAbnormalState();
        Assert.IsFalse(AbnormalAnimFreezeGate.IsFrozen(animator));
        Assert.AreEqual(1f, animator.speed, 0.0001f);
    }
}