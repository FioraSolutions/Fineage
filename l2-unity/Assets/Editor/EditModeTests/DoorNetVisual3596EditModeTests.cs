using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>#3596: DoorStatus apply — colliders, pose without spurious animation, late mesh bind.</summary>
public sealed class DoorNetVisual3596EditModeTests
{
    const BindingFlags InstanceAny = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    GameObject _root;
    DoorNetVisual _visual;
    GameObject _meshGo;
    BoxCollider _collider;

    [SetUp]
    public void SetUp()
    {
        _root = new GameObject("door-visual-root");
        _meshGo = new GameObject("mesh");
        _meshGo.transform.SetParent(_root.transform);
        _collider = _meshGo.AddComponent<BoxCollider>();
        _meshGo.AddComponent<Animator>();
        _visual = _root.AddComponent<DoorNetVisual>();
        _visual.Init(9001);
        AttachMeshToVisual();
    }

    [TearDown]
    public void TearDown()
    {
        if (_root != null)
            UnityEngine.Object.DestroyImmediate(_root);
    }

    void AttachMeshToVisual()
    {
        var list = (List<Collider>)typeof(DoorNetVisual)
            .GetField("_colliders", InstanceAny)
            .GetValue(_visual);
        list.Clear();
        list.Add(_collider);
        typeof(DoorNetVisual).GetField("_meshRoot", InstanceAny)?.SetValue(_visual, _meshGo.transform);
    }

    void DetachMeshFromVisual()
    {
        typeof(DoorNetVisual).GetField("_meshRoot", InstanceAny)?.SetValue(_visual, null);
        var list = (List<Collider>)typeof(DoorNetVisual)
            .GetField("_colliders", InstanceAny)
            .GetValue(_visual);
        list.Clear();
    }

    void SetPendingMeshBind(bool value) =>
        typeof(DoorNetVisual).GetField("_pendingMeshBind", InstanceAny)?.SetValue(_visual, value);

    [Test]
    public void ApplyStatus_closed_enables_collider()
    {
        _visual.ApplyStatus(open: false, curHp: 100, maxHp: 100, attackable: false);
        Assert.IsFalse(_visual.IsOpen);
        Assert.IsTrue(_collider.enabled);
    }

    [Test]
    public void ApplyStatus_open_disables_collider()
    {
        _visual.ApplyStatus(open: true, curHp: 100, maxHp: 100, attackable: false);
        Assert.IsTrue(_visual.IsOpen);
        Assert.IsFalse(_collider.enabled);
    }

    [Test]
    public void ApplyStatus_toggle_flips_collider()
    {
        _visual.ApplyStatus(open: false, curHp: 100, maxHp: 100, attackable: false);
        _visual.ApplyStatus(open: true, curHp: 100, maxHp: 100, attackable: false);
        Assert.IsFalse(_collider.enabled);
        _visual.ApplyStatus(open: false, curHp: 100, maxHp: 100, attackable: false);
        Assert.IsTrue(_collider.enabled);
    }

    [Test]
    public void Hp_only_status_during_open_does_not_retrigger_animation()
    {
        _visual.ApplyStatus(open: false, curHp: 100, maxHp: 100, attackable: false);
        _visual.ApplyStatus(open: true, curHp: 100, maxHp: 100, attackable: false);
        Assert.AreEqual(1, _visual.VisualTriggerCount);

        _visual.ApplyStatus(open: true, curHp: 40, maxHp: 100, attackable: false);
        Assert.AreEqual(1, _visual.VisualTriggerCount, "HP-only DoorStatus must not fire Open/Close again");
        Assert.IsFalse(_collider.enabled);
    }

    [Test]
    public void First_status_open_with_mesh_bind_snaps_without_open_animation()
    {
        DetachMeshFromVisual();
        typeof(DoorNetVisual).GetField("_open", InstanceAny)?.SetValue(_visual, false);
        AttachMeshToVisual();
        SetPendingMeshBind(true);

        _visual.ApplyStatus(open: true, curHp: 100, maxHp: 100, attackable: false);

        Assert.IsTrue(_visual.IsOpen);
        Assert.AreEqual(0, _visual.VisualTriggerCount, "already-open first bind must not play open animation");
        Assert.IsFalse(_collider.enabled);
    }

    [Test]
    public void Late_mesh_bind_after_status_snaps_pose_and_collider()
    {
        DetachMeshFromVisual();
        _visual.ApplyStatus(open: true, curHp: 100, maxHp: 100, attackable: false);
        Assert.IsTrue(_visual.IsOpen);

        AttachMeshToVisual();
        SetPendingMeshBind(true);
        _visual.ApplyStatus(open: true, curHp: 100, maxHp: 100, attackable: false);

        Assert.AreEqual(0, _visual.VisualTriggerCount);
        Assert.IsFalse(_collider.enabled);
    }
}