using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using Object = UnityEngine.Object;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>#3123: synchronous NpcInfo/CharInfo wire ingress and orphan MagicSkillUse buffering.</summary>
public sealed class Issue3123MagicSkillUseWireIngressEditModeTests
{
    const int ObjectId = 93123;
    const int WarCrySkillId = 4092;
    const int HitMs = 2000;
    const int CastMs = 2500;

    static readonly FieldInfo ControllerMovesField = typeof(ControllerPacketServices).GetField(
        "_moves",
        BindingFlags.Static | BindingFlags.NonPublic);

    PacketApplyQueue _previousQueue;
    PendingSpawnCl3EditModeWorldHarness _harness;
    WorldPacketApply _apply;
    MonsterEntity _entity;

    [OneTimeSetUp]
    public void BindSkillgrp() => EditModeSkillgrp.Bind();

    [SetUp]
    public void SetUp()
    {
        _harness = new PendingSpawnCl3EditModeWorldHarness();
        _apply = _harness.Apply;
        ControllerPacketServices.EditorClearMovesBinding();
        ControllerMovesField.SetValue(null, new WorldPacketApplyPendingNpcPacketsEditModeTests.RecordingMoves());
        ControllerPacketServices.Bind(gameWorld: _harness.World);

        var mobGo = new GameObject("mob_3123");
        _entity = mobGo.AddComponent<MonsterEntity>();
        _entity.Identity = new EntityIdentity { Id = ObjectId, Name = "mob" };
        _entity.Status = new Status();
        _entity.Stats = new Stats();
        _entity.SetDead(false);
        _entity.Status.SetHp(100);

        _previousQueue = (PacketApplyQueue)typeof(QueueApplyIncomingPacketServices)
            .GetField("_applyQueue", BindingFlags.Static | BindingFlags.NonPublic)
            ?.GetValue(null);
        QueueApplyIncomingPacketServices.Bind(applyQueue: _harness.ApplyQueue);
        LocatorApplyIncomingPacketServices.Bind(
            gameWorld: _harness.World,
            worldApply: _apply,
            manager: _harness.Manager);

        StorageNpc.getInstance().ClearKnownlist();
        MarkNpcSpawnPending(_harness.World, ObjectId);
    }

    [TearDown]
    public void TearDown()
    {
        QueueApplyIncomingPacketServices.Bind(applyQueue: _previousQueue);
        LocatorApplyIncomingPacketServices.Bind(gameWorld: null, worldApply: null);
        ControllerPacketServices.EditorClearGameWorldBinding();
        ControllerPacketServices.EditorClearMovesBinding();
        if (_entity != null)
            Object.DestroyImmediate(_entity.gameObject);
        _harness?.Dispose();
        _harness = null;
    }

    [Test]
    public void NpcInfo_ingress_sets_expected_spawn_before_queued_MagicSkillUse_defers_not_orphan()
    {
        NpcInfoDto npc = _harness.MakeGremlinNpc(ObjectId, maxHp: 500, curHp: 500);
        NpcOrPetInfoApplyIncomingPacketServices.Apply(npc);

        Assert.IsTrue(_apply.IsExpectedSpawn(ObjectId));
        _apply.MagicSkillUse(MakeUse());

        Assert.AreEqual(1, GetPendingCastEventCount(ObjectId));
        Assert.AreEqual(0, GetOrphanCastEventCount(ObjectId));
    }

    [Test]
    public void Orphan_MagicSkillUse_replays_when_NpcInfo_arrives_within_ttl()
    {
        _apply.MagicSkillUse(MakeUse());
        Assert.AreEqual(1, GetOrphanCastEventCount(ObjectId));
        Assert.AreEqual(0, GetPendingCastEventCount(ObjectId));

        NpcInfoDto npc = _harness.MakeGremlinNpc(ObjectId, maxHp: 500, curHp: 500);
        StorageNpc.getInstance().AddNpcInfo(npc);
        _apply.OnNpcInfoWireApplied(npc);

        Assert.AreEqual(0, GetOrphanCastEventCount(ObjectId));
        Assert.AreEqual(1, GetPendingCastEventCount(ObjectId));

        RegisterMob();
        Assert.AreEqual(EntityActionKind.Skill, _entity.ActionSlot.Action);
    }

    [Test]
    public void Orphan_MagicSkillUse_ttl_expiry_logs_once_and_drops_buffer()
    {
        _apply.MagicSkillUse(MakeUse());
        SetOrphanFirstEnqueued(ObjectId, Time.realtimeSinceStartupAsDouble - 6d);

        LogAssert.Expect(
            LogType.Warning,
            new Regex("\\[MagicSkillUse\\] orphan cast buffer expired objectId=" + ObjectId));

        _apply.MagicSkillUse(MakeUse(objectId: ObjectId + 1));
        Assert.AreEqual(0, GetOrphanCastEventCount(ObjectId));

        LogAssert.NoUnexpectedReceived();
    }

    [Test]
    public void Unresolvable_npc_spawn_clears_pending_casts_with_error_log()
    {
        _apply.NoteExpectedSpawn(ObjectId);
        _apply.MagicSkillUse(MakeUse());
        Assert.AreEqual(1, GetPendingCastEventCount(ObjectId));

        NpcInfoDto npc = _harness.MakeGremlinNpc(ObjectId, maxHp: 500, curHp: 500);
        npc.Identity.NpcId = 99_999_999;

        LogAssert.Expect(
            LogType.Error,
            new Regex(
                "\\[WorldSpawn\\] npc spawn unresolvable objectId="
                + ObjectId
                + " npcId="
                + npc.Identity.NpcId
                + " clearedPendingCastEvents=1"));

        _apply.UpdateNpc(npc);
        Assert.AreEqual(0, GetPendingCastEventCount(ObjectId));
        Assert.AreEqual(0, GetOrphanCastEventCount(ObjectId));
        LogAssert.NoUnexpectedReceived();
    }

    MagicSkillUseDto MakeUse(int objectId = ObjectId)
    {
        var dto = new MagicSkillUseDto();
        dto.InitFromNet(objectId, 0, WarCrySkillId, 1, HitMs, CastMs, 0, 0, 0, 0, 0, 0, 0);
        return dto;
    }

    void RegisterMob()
    {
        var animations = (AnimationManager)typeof(World).GetField(
            "_animations",
            BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_harness.World);
        if (animations != null && !animations.TryGetEntityHandle(ObjectId, out _))
        {
            animations.RegisterController(
                ObjectId,
                new SkillAnimationUnplayablePhaseEditModeTests.FakeAnimationController("MMagic"),
                _entity);
        }

        ClearNpcSpawnPending(_harness.World, ObjectId);
        _harness.World.RegisterNpc(_entity);
        _apply.CompleteAsyncNpcSpawn(ObjectId);
    }

    int GetPendingCastEventCount(int objectId) => GetTrackEventCount("_pendingCastTracks", objectId);

    int GetOrphanCastEventCount(int objectId) => GetTrackEventCount("_orphanCastTracks", objectId);

    int GetTrackEventCount(string fieldName, int objectId)
    {
        FieldInfo field = typeof(WorldPacketApply).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        var dict = (IDictionary)field.GetValue(_apply);
        if (!dict.Contains(objectId))
            return 0;
        object track = dict[objectId];
        FieldInfo eventsField = track.GetType().GetField("Events", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        var events = (IList)eventsField.GetValue(track);
        return events.Count;
    }

    static void MarkNpcSpawnPending(World world, int objectId)
    {
        FieldInfo field = typeof(World).GetField(
            "_pendingAsyncNpcSpawns",
            BindingFlags.Instance | BindingFlags.NonPublic);
        var pending = (HashSet<int>)field.GetValue(world);
        pending.Add(objectId);
    }

    static void ClearNpcSpawnPending(World world, int objectId)
    {
        FieldInfo field = typeof(World).GetField(
            "_pendingAsyncNpcSpawns",
            BindingFlags.Instance | BindingFlags.NonPublic);
        var pending = (HashSet<int>)field.GetValue(world);
        pending.Remove(objectId);
    }

    void SetOrphanFirstEnqueued(int objectId, double firstRealtime)
    {
        FieldInfo field = typeof(WorldPacketApply).GetField("_orphanCastTracks", BindingFlags.Instance | BindingFlags.NonPublic);
        var dict = (IDictionary)field.GetValue(_apply);
        object track = dict[objectId];
        FieldInfo firstField = track.GetType().GetField(
            "FirstEnqueuedRealtime",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        firstField.SetValue(track, firstRealtime);
    }
}