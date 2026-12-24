using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class WorldPacketApplyNpcSpawnEventEditModeTests
{
    GameObject _worldGo;
    GameObject _mgrGo;
    RecordingGameEventBus _events;
    WorldPacketApply _apply;

    [SetUp]
    public void SetUp()
    {
        _events = new RecordingGameEventBus();
        _mgrGo = new GameObject("gm");
        var manager = _mgrGo.AddComponent<GameManager>();
        manager.WorldSpawnReady = true;

        _worldGo = new GameObject("world");
        var world = _worldGo.AddComponent<World>();
        MarkNpcSpawnPending(world, 91001);

        _apply = new WorldPacketApply(null, null, null, null, null, null, manager, null, _events);
        WorldApplyPacketServices.Bind(gameWorld: world, manager: manager, worldApply: _apply);
    }

    [TearDown]
    public void TearDown()
    {
        WorldApplyPacketServices.Bind(gameWorld: null, manager: null, worldApply: null);
        if (_worldGo != null)
            UnityEngine.Object.DestroyImmediate(_worldGo);
        if (_mgrGo != null)
            UnityEngine.Object.DestroyImmediate(_mgrGo);
    }

    [Test]
    public void UpdateNpc_does_not_publish_EntitySpawnedEvent_while_async_spawn_pending()
    {
        _apply.UpdateNpc(new NpcInfoDto
        {
            Identity = new EntityIdentity { Id = 91001, NpcId = 20001 },
        });
        Assert.AreEqual(0, _events.EntitySpawnedIds.Count);
    }

    [Test]
    public void CompleteAsyncNpcSpawn_publishes_EntitySpawnedEvent_once()
    {
        _apply.CompleteAsyncNpcSpawn(91001);
        Assert.AreEqual(1, _events.EntitySpawnedIds.Count);
        Assert.AreEqual(91001, _events.EntitySpawnedIds[0]);
    }

    static void MarkNpcSpawnPending(World world, int objectId)
    {
        FieldInfo field = typeof(World).GetField(
            "_pendingAsyncNpcSpawns",
            BindingFlags.Instance | BindingFlags.NonPublic);
        var pending = (HashSet<int>)field.GetValue(world);
        pending.Add(objectId);
    }

    sealed class RecordingGameEventBus : IGameEventBus
    {
        public List<int> EntitySpawnedIds { get; } = new List<int>();

        public void Publish<T>(in T gameEvent) where T : struct
        {
            if (gameEvent is EntitySpawnedEvent spawned)
                EntitySpawnedIds.Add(spawned.ObjectId);
        }

        public IDisposable Subscribe<T>(Action<T> handler) where T : struct => null;
    }
}