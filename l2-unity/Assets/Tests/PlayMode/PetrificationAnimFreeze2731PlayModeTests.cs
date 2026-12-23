using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #2731 PlayMode: frozen animator registration survives frame ticks and blocks speed restore.
/// Entity/visual wiring is covered in EditMode (Assembly-CSharp); this assembly exercises the gate + AnimPlayback seam only.
/// </summary>
public sealed class PetrificationAnimFreeze2731PlayModeTests
{
    [UnityTest]
    public IEnumerator Freeze_gate_blocks_animator_speed_across_frames()
    {
        AbnormalAnimFreezeGate.ClearAll();
        var go = new GameObject("PlayModePetrify2731");
        Animator animator = go.AddComponent<Animator>();
        AnimPlayback.SetAnimatorSpeed(animator, 1f);

        AbnormalAnimFreezeGate.SetFrozen(animator, true);
        AnimPlayback.SetAnimatorSpeed(animator, 0f);

        yield return null;

        AnimPlayback.SetAnimatorSpeed(animator, 1.5f);
        Assert.AreEqual(0f, animator.speed, 0.0001f);
        Assert.IsTrue(AbnormalAnimFreezeGate.IsFrozen(animator));

        yield return null;
        Assert.AreEqual(0f, animator.speed, 0.0001f);

        AbnormalAnimFreezeGate.ClearAnimator(animator);
        AnimPlayback.SetAnimatorSpeed(animator, 1f);
        Assert.AreEqual(1f, animator.speed, 0.0001f);

        Object.Destroy(go);
        AbnormalAnimFreezeGate.ClearAll();
    }
}