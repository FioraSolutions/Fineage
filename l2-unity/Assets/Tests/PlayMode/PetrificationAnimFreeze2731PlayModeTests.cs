using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #2731 PlayMode: abnormal petrify row freezes animator in a live player loop tick.
/// </summary>
public sealed class PetrificationAnimFreeze2731PlayModeTests
{
    [UnityTest]
    public IEnumerator Petrify_holds_animator_speed_zero_across_frames()
    {
        AbnormalAnimFreezeGate.ClearAll();
        var go = new GameObject("PlayModePetrify2731");
        Entity entity = go.AddComponent<Entity>();
        Animator animator = go.AddComponent<Animator>();
        AnimPlayback.SetAnimatorSpeed(animator, 1f);

        entity.ReplaceTargetEffects(new List<EffectHolder>
        {
            new EffectHolder(4515, 1, 30, "HOLD_2", "FLESH_STONE"),
        });

        yield return null;

        AnimPlayback.SetAnimatorSpeed(animator, 1.5f);
        Assert.AreEqual(0f, animator.speed, 0.0001f);

        yield return null;

        Assert.IsTrue(go.GetComponent<EntityAbnormalVisuals>().IsAnimFrozen);
        Assert.AreEqual(0f, animator.speed, 0.0001f);

        entity.ClearAbnormalState();
        Object.Destroy(go);
        AbnormalAnimFreezeGate.ClearAll();
    }
}