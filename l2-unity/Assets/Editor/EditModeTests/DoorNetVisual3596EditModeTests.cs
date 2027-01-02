using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>#3596: DoorStatus apply toggles child colliders with open state.</summary>
public sealed class DoorNetVisual3596EditModeTests
{
    const BindingFlags InstanceAny = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    GameObject _root;
    DoorNetVisual _visual;
    BoxCollider _collider;

    [SetUp]
    public void SetUp()
    {
        _root = new GameObject("door-visual-root");
        var meshGo = new GameObject("mesh");
        meshGo.transform.SetParent(_root.transform);
        _collider = meshGo.AddComponent<BoxCollider>();
        _visual = _root.AddComponent<DoorNetVisual>();
        _visual.Init(9001);
        typeof(DoorNetVisual).GetField("_meshRoot", InstanceAny)?.SetValue(_visual, meshGo.transform);
        var list = (System.Collections.Generic.List<Collider>)typeof(DoorNetVisual)
            .GetField("_colliders", InstanceAny)
            .GetValue(_visual);
        list.Clear();
        list.Add(_collider);
    }

    [TearDown]
    public void TearDown()
    {
        if (_root != null)
            Object.DestroyImmediate(_root);
    }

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
}