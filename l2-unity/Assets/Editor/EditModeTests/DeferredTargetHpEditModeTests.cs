using NUnit.Framework;
using UnityEngine;

/// <summary>#2457: target HP from StatusUpdate waits for the presented hit row and never hangs.</summary>
public sealed class DeferredTargetHpEditModeTests
{
    GameObject _go;
    Entity _target;
    const int Id = 7001;

    [SetUp]
    public void SetUp()
    {
        DeferredTargetHp.ClearAll();
        _go = new GameObject("deferred_hp_target");
        _target = _go.AddComponent<MonsterEntity>();
        _target.Status = new Status();
        _target.Status.SetHp(100);
    }

    [TearDown]
    public void TearDown()
    {
        DeferredTargetHp.ClearAll();
        Object.DestroyImmediate(_go);
    }

    [Test]
    public void HpDropBeforeAttackShot_isHeld_thenAppliedWhenRowPresented()
    {
        DeferredTargetHp.BookRows(Id, 2);
        Assert.IsTrue(DeferredTargetHp.TryHoldHpDrop(_target, Id, 80, 0f));
        Assert.AreEqual(100, _target.Status.GetHp(), "HP must not drop before the hit is shown");

        DeferredTargetHp.OnRowPresented(Id);
        Assert.AreEqual(80, _target.Status.GetHp(), "HP drops together with the presented hit");
    }

    [Test]
    public void SecondHit_heldUntilItsOwnShot()
    {
        DeferredTargetHp.BookRows(Id, 2);
        DeferredTargetHp.TryHoldHpDrop(_target, Id, 90, 0f);
        DeferredTargetHp.OnRowPresented(Id);
        Assert.AreEqual(90, _target.Status.GetHp());

        Assert.IsTrue(DeferredTargetHp.TryHoldHpDrop(_target, Id, 70, 0.5f));
        Assert.AreEqual(90, _target.Status.GetHp());
        DeferredTargetHp.OnRowPresented(Id);
        Assert.AreEqual(70, _target.Status.GetHp());
    }

    [Test]
    public void StatusUpdateAfterPresentation_appliesImmediately()
    {
        DeferredTargetHp.BookRows(Id, 1);
        DeferredTargetHp.OnRowPresented(Id);
        Assert.IsFalse(DeferredTargetHp.TryHoldHpDrop(_target, Id, 60, 0f));
    }

    [Test]
    public void TargetWithoutBookedRows_isNotHeld()
    {
        Assert.IsFalse(DeferredTargetHp.TryHoldHpDrop(_target, Id, 50, 0f));
    }

    [Test]
    public void HeldHp_isAppliedOnTimeout()
    {
        DeferredTargetHp.BookRows(Id, 1);
        Assert.IsTrue(DeferredTargetHp.TryHoldHpDrop(_target, Id, 40, 10f));
        DeferredTargetHp.Tick(10f + DeferredTargetHp.TimeoutSeconds - 0.1f);
        Assert.AreEqual(100, _target.Status.GetHp());
        DeferredTargetHp.Tick(10f + DeferredTargetHp.TimeoutSeconds);
        Assert.AreEqual(40, _target.Status.GetHp());
    }

    [Test]
    public void DroppedSwing_releasesHeldHp()
    {
        DeferredTargetHp.BookRows(Id, 1);
        DeferredTargetHp.TryHoldHpDrop(_target, Id, 30, 0f);
        DeferredTargetHp.ReleaseSwing(Id, 1);
        Assert.AreEqual(30, _target.Status.GetHp());
    }
}
