using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>#2393: failed NPC initialization must not leave an active unregistered ghost in the scene.</summary>
public sealed class NpcSpawnFinalizeEditModeTests
{
    GameObject _tearDownGo;

    [TearDown]
    public void TearDown()
    {
        if (_tearDownGo != null)
            UnityEngine.Object.DestroyImmediate(_tearDownGo);
        _tearDownGo = null;
    }

    [Test]
    public void FinalizeNpcSpawnAfterInit_destroys_game_object_when_initialize_throws()
    {
        var go = new GameObject("spawn_ghost_probe");
        go.SetActive(false);
        _tearDownGo = go;
        var identity = new EntityIdentity { Id = 42, Name = "probe", EntityType = EntityType.Monster };

        LogAssert.Expect(LogType.Error, new Regex("Destroy may not be called from edit mode"));

        var ex = Assert.Throws<InvalidOperationException>(() =>
            EntitySpawnShared.FinalizeNpcSpawnAfterInit(
                go,
                identity,
                go.AddComponent<MonsterEntity>(),
                () => throw new InvalidOperationException("InterludeAnimResourceTake: probe init failure"),
                _ => { },
                _ => { }));

        StringAssert.Contains("probe init failure", ex.Message);
        Assert.IsFalse(go.activeInHierarchy, "Failed spawn must not leave a visible active instance");
    }

    [Test]
    public void FinalizeNpcSpawnAfterInit_leaves_inactive_until_initialize_succeeds()
    {
        var go = new GameObject("spawn_activate_probe");
        go.SetActive(false);
        var entity = go.AddComponent<MonsterEntity>();
        var identity = new EntityIdentity { Id = 43, Name = "probe_ok", EntityType = EntityType.Monster };
        bool initRan = false;

        EntitySpawnShared.FinalizeNpcSpawnAfterInit(
            go,
            identity,
            entity,
            () => initRan = true,
            _ => { },
            _ => { });

        Assert.IsTrue(initRan);
        Assert.IsTrue(go.activeInHierarchy);
        _tearDownGo = go;
    }

    [Test]
    public void FinalizeNpcSpawnAfterInit_invokes_afterActivated_before_registerInWorld()
    {
        var go = new GameObject("spawn_order_probe");
        go.SetActive(false);
        var entity = go.AddComponent<MonsterEntity>();
        var identity = new EntityIdentity { Id = 44, Name = "probe_order", EntityType = EntityType.Monster };
        var order = new List<string>();

        EntitySpawnShared.FinalizeNpcSpawnAfterInit(
            go,
            identity,
            entity,
            () => { },
            _ => order.Add("afterActivated"),
            _ => order.Add("registerInWorld"));

        Assert.AreEqual(2, order.Count);
        Assert.AreEqual("afterActivated", order[0]);
        Assert.AreEqual("registerInWorld", order[1]);
        _tearDownGo = go;
    }
}