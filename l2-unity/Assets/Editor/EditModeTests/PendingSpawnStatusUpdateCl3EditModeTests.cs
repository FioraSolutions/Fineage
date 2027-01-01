using System.Collections.Generic;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>CL-3 (#2758): StatusUpdate while spawn is budget- or async-deferred.</summary>
public sealed class PendingSpawnStatusUpdateCl3EditModeTests
{
    const int CurHp = (int)StatusUpdate.AttributeType.CUR_HP;
    const int MaxHp = (int)StatusUpdate.AttributeType.MAX_HP;
    const int CurMp = (int)StatusUpdate.AttributeType.CUR_MP;

    PendingSpawnCl3EditModeWorldHarness _harness;
    MonsterEntity _entity;

    [SetUp]
    public void SetUp()
    {
        _harness = new PendingSpawnCl3EditModeWorldHarness();
        var mobGo = new GameObject("mob_fixture");
        _entity = mobGo.AddComponent<MonsterEntity>();
        _entity.Identity = new EntityIdentity { Id = 42, Name = "mob" };
        _entity.Status = new Status();
        _entity.Stats = new Stats();
    }

    [TearDown]
    public void TearDown()
    {
        if (_entity != null)
            UnityEngine.Object.DestroyImmediate(_entity.gameObject);
        _harness?.Dispose();
        _harness = null;
    }

    [Test]
    public void Knownlist_200_in_StorageNpc_flush_budget_defer_newer_StatusUpdate_and_real_spawn_starts()
    {
        LogAssert.NoUnexpectedReceived();

        const int count = 200;
        const int baseId = 50_000;
        const int staleHp = 400;
        const int maxHp = 2000;
        var finalHp = new Dictionary<int, int>(count);

        for (int i = 0; i < count; i++)
            _harness.StageKnownlistNpc(_harness.MakeGremlinNpc(baseId + i, maxHp, staleHp));

        for (int i = 0; i < count; i++)
            Assert.IsTrue(_harness.Apply.IsExpectedSpawn(baseId + i));

        for (int i = 0; i < count; i++)
        {
            int id = baseId + i;
            int hp = 1000 + i;
            finalHp[id] = hp;
            Assert.IsTrue(_harness.Apply.TryDeferStatusUntilSpawned(id, new List<StatusUpdate.Attribute>
            {
                new StatusUpdate.Attribute(CurHp, hp),
            }, hpIsSkillCost: false));
        }

        SpawnFrameBudget.ForceResetFrameCountersForEditModeTests();
        SpawnFrameBudget.BeginFrame();
        _harness.Apply.FlushKnownlist();
        Assert.AreEqual(SpawnFrameBudget.MaxSpawnsPerFrame, SpawnFrameBudget.Spawned);

        int totalSpawnStarts = SpawnFrameBudget.Spawned;
        int frame = 0;
        while (totalSpawnStarts < count && frame < 500)
        {
            // EditMode often keeps one Unity frame across pump batches; reset budget between logical frames.
            SpawnFrameBudget.ForceResetFrameCountersForEditModeTests();
            _harness.PumpDeferredApplyAndSpawnBudgetFrames();
            totalSpawnStarts += SpawnFrameBudget.Spawned;
            frame++;
        }

        Assert.AreEqual(count, totalSpawnStarts);
        Assert.AreEqual(count, _harness.Events.EntitySpawnedIds.Count);
        CollectionAssert.AllItemsAreUnique(_harness.Events.EntitySpawnedIds);

        int registered = _harness.CountSpawnedEntities(baseId, count);
        Assert.AreEqual(count, registered, "every mob must register via UpdateNpc spawn, not manual RegisterNpc");

        for (int i = 0; i < count; i++)
        {
            int id = baseId + i;
            Entity e = _harness.Entities.GetOrNull(id);
            Assert.NotNull(e, "id=" + id);
            Assert.AreEqual(finalHp[id], (int)e.Status.GetHp(), "id=" + id);
        }

        LogAssert.NoUnexpectedReceived();
    }

    [Test]
    public void Knownlist_200_flush_first_then_status_defer_budget_and_unique_spawns()
    {
        LogAssert.NoUnexpectedReceived();

        const int count = 200;
        const int baseId = 55_000;
        const int maxHp = 2000;
        var finalHp = new Dictionary<int, int>(count);

        for (int i = 0; i < count; i++)
            _harness.StageKnownlistNpc(_harness.MakeGremlinNpc(baseId + i, maxHp, curHp: 400));

        SpawnFrameBudget.ForceResetFrameCountersForEditModeTests();
        SpawnFrameBudget.BeginFrame();
        _harness.Apply.FlushKnownlist();

        int deferred = 0;
        for (int i = 0; i < count; i++)
        {
            int id = baseId + i;
            int hp = 1000 + i;
            finalHp[id] = hp;
            var attrs = new List<StatusUpdate.Attribute> { new StatusUpdate.Attribute(CurHp, hp) };
            if (_harness.Apply.TryDeferStatusUntilSpawned(id, attrs, hpIsSkillCost: false))
                deferred++;
            else
                _harness.World.StatusUpdate(id, attrs);
        }

        Assert.AreEqual(count - SpawnFrameBudget.MaxSpawnsPerFrame, deferred);

        int totalSpawnStarts = SpawnFrameBudget.Spawned;
        int frame = 0;
        while (totalSpawnStarts < count && frame < 500)
        {
            SpawnFrameBudget.ForceResetFrameCountersForEditModeTests();
            _harness.PumpDeferredApplyAndSpawnBudgetFrames();
            totalSpawnStarts += SpawnFrameBudget.Spawned;
            frame++;
        }

        Assert.AreEqual(count, totalSpawnStarts);
        Assert.AreEqual(count, _harness.Events.EntitySpawnedIds.Count);
        CollectionAssert.AllItemsAreUnique(_harness.Events.EntitySpawnedIds);

        for (int i = 0; i < count; i++)
        {
            int id = baseId + i;
            Entity e = _harness.Entities.GetOrNull(id);
            Assert.NotNull(e, "id=" + id);
            Assert.AreEqual(finalHp[id], (int)e.Status.GetHp(), "id=" + id);
        }

        LogAssert.NoUnexpectedReceived();
    }

    [Test]
    public void NpcInfo_then_StatusUpdate_then_newer_NpcInfo_presence_wins_at_spawn()
    {
        LogAssert.NoUnexpectedReceived();

        const int id = 50_010;
        const int maxHp = 2000;
        NpcInfoDto first = _harness.MakeGremlinNpc(id, maxHp, curHp: 400);
        _harness.Apply.OnNpcInfoWireApplied(first);
        _harness.Apply.TryDeferStatusUntilSpawned(id, new List<StatusUpdate.Attribute>
        {
            new StatusUpdate.Attribute(CurHp, 876),
        }, hpIsSkillCost: false);
        NpcInfoDto newerPresence = _harness.MakeGremlinNpc(id, maxHp, curHp: 300);
        _harness.Apply.OnNpcInfoWireApplied(newerPresence);

        SpawnFrameBudget.ForceResetFrameCountersForEditModeTests();
        SpawnFrameBudget.BeginFrame();
        _harness.Apply.UpdateNpc(newerPresence);
        _harness.PumpDeferredApplyAndSpawnBudgetFrames();

        Entity spawned = _harness.Entities.GetOrNull(id);
        Assert.NotNull(spawned);
        Assert.AreEqual(300, (int)spawned.Status.GetHp());
        LogAssert.NoUnexpectedReceived();
    }

    [Test]
    public void UpdateNpc_retry_does_not_remerge_stale_npc_presence_after_wire_apply()
    {
        LogAssert.NoUnexpectedReceived();

        const int id = 50_001;
        NpcInfoDto stale = _harness.MakeGremlinNpc(id, maxHp: 2000, curHp: 400);
        _harness.Apply.OnNpcInfoWireApplied(stale);

        SpawnFrameBudget.BeginFrame();
        for (int i = 0; i < SpawnFrameBudget.MaxSpawnsPerFrame; i++)
            _harness.Apply.UpdateNpc(_harness.MakeGremlinNpc(60_000 + i, maxHp: 2000, curHp: 100));

        _harness.Apply.UpdateNpc(stale);
        Assert.Greater(_harness.DeferredPump.PendingCount, 0);

        const int newerHp = 876;
        _harness.Apply.TryDeferStatusUntilSpawned(id, new List<StatusUpdate.Attribute>
        {
            new StatusUpdate.Attribute(CurHp, newerHp),
        }, hpIsSkillCost: false);

        SpawnFrameBudget.BeginFrame();
        _harness.PumpDeferredApplyAndSpawnBudgetFrames();

        Assert.IsNull(_harness.Entities.GetOrNull(id));
        SpawnFrameBudget.ForceResetFrameCountersForEditModeTests();
        SpawnFrameBudget.BeginFrame();
        _harness.PumpDeferredApplyAndSpawnBudgetFrames();
        Entity retried = _harness.Entities.GetOrNull(id);
        Assert.IsNotNull(retried, "deferred retry must complete spawn registration");

        Assert.AreEqual(newerHp, (int)retried.Status.GetHp());
        LogAssert.NoUnexpectedReceived();
    }

    [Test]
    public void Immediate_gremlin_spawn_publishes_EntitySpawnedEvent_once()
    {
        LogAssert.NoUnexpectedReceived();

        const int id = 91_001;
        NpcInfoDto npc = _harness.MakeGremlinNpc(id, maxHp: 500, curHp: 400);
        _harness.Apply.OnNpcInfoWireApplied(npc);

        SpawnFrameBudget.BeginFrame();
        _harness.Apply.UpdateNpc(npc);

        Assert.IsNotNull(_harness.Entities.GetOrNull(id));
        Assert.AreEqual(1, _harness.Events.EntitySpawnedIds.Count);
        Assert.AreEqual(id, _harness.Events.EntitySpawnedIds[0]);
        LogAssert.NoUnexpectedReceived();
    }

    [Test]
    public void CharInfo_untrusted_hp_does_not_clobber_deferred_StatusUpdate()
    {
        const int id = 92_002;
        var status = new PlayerStatus();
        status.SetHp(0);
        status.SetMp(10);
        var info = CharInfoDto.FromKnownlist(
            new EntityIdentity { Id = id, Name = "player" },
            status,
            new PlayerStats { MaxHp = 1000, MaxMp = 200 },
            new PlayerAppearance(),
            alikeDead: false,
            curHpAuthoritative: false);
        _harness.Apply.OnCharInfoWireApplied(info);
        _harness.Apply.TryDeferStatusUntilSpawned(id, new List<StatusUpdate.Attribute>
        {
            new StatusUpdate.Attribute(CurHp, 700),
        }, hpIsSkillCost: false);

        var userGo = new GameObject("user");
        var user = userGo.AddComponent<UserEntity>();
        user.Identity = new EntityIdentity { Id = id };
        user.Status = new Status();
        user.Stats = new Stats();
        _harness.World.RegisterUser(user);

        Assert.AreEqual(700, (int)user.Status.GetHp());
        UnityEngine.Object.DestroyImmediate(userGo);
    }

    [Test]
    public void NpcInfo_and_StatusUpdate_before_GameWorld_bind_then_spawn_shows_new_hp()
    {
        const int id = 93_003;
        const int newerHp = 812;
        _harness.Dispose();
        _harness = new PendingSpawnCl3EditModeWorldHarness(bindGameWorld: false);
        NpcInfoDto npc = _harness.MakeGremlinNpc(id, maxHp: 2000, curHp: 400);
        _harness.Apply.OnNpcInfoWireApplied(npc);
        _harness.Apply.TryDeferStatusUntilSpawned(id, new List<StatusUpdate.Attribute>
        {
            new StatusUpdate.Attribute(CurHp, newerHp),
        }, hpIsSkillCost: false);

        _harness.BindGameWorldServices();

        SpawnFrameBudget.ForceResetFrameCountersForEditModeTests();
        SpawnFrameBudget.BeginFrame();
        _harness.Apply.UpdateNpc(npc);
        _harness.PumpDeferredApplyAndSpawnBudgetFrames();

        Entity spawned = _harness.Entities.GetOrNull(id);
        Assert.NotNull(spawned);
        Assert.AreEqual(newerHp, (int)spawned.Status.GetHp());
    }

    [Test]
    public void Repeated_NpcInfo_updates_presence_hp_without_dropping_other_attributes()
    {
        int id = 77;
        _harness.Apply.NoteExpectedSpawn(id);
        _harness.Apply.TryDeferStatusUntilSpawned(id, new List<StatusUpdate.Attribute>
        {
            new StatusUpdate.Attribute(CurMp, 333),
        }, hpIsSkillCost: false);

        var first = _harness.MakeGremlinNpc(id, maxHp: 500, curHp: 400);
        var second = _harness.MakeGremlinNpc(id, maxHp: 600, curHp: 450);
        _harness.Apply.MergePendingPresenceFromNpc(first);
        _harness.Apply.MergePendingPresenceFromNpc(second);

        _entity.Identity.Id = id;
        _harness.Entities.RegisterNpc(id, _entity);
        _harness.Apply.OnEntityRegistered(id);

        Assert.AreEqual(450, (int)_entity.Status.GetHp());
        Assert.AreEqual(600, _entity.Stats.MaxHp);
        Assert.AreEqual(333, (int)_entity.Status.GetMp());
    }

    [Test]
    public void Hp_zero_then_Die_before_spawn_leaves_mob_dead_after_flush()
    {
        int id = 88;
        _harness.Apply.NoteExpectedSpawn(id);
        _harness.Apply.TryDeferStatusUntilSpawned(id, new List<StatusUpdate.Attribute>
        {
            new StatusUpdate.Attribute(CurHp, 0),
        }, hpIsSkillCost: false);
        _harness.Apply.Die(DieDto.FromZoneWire(id));

        _entity.Identity.Id = id;
        _harness.World.RegisterNpc(_entity);

        Assert.IsTrue(_entity.GetDead());
        Assert.AreEqual(0, (int)_entity.Status.GetHp());
    }

    [Test]
    public void Max_hp_rises_before_cur_hp_on_flush()
    {
        int id = 99;
        _harness.Apply.NoteExpectedSpawn(id);
        _harness.Apply.TryDeferStatusUntilSpawned(id, new List<StatusUpdate.Attribute>
        {
            new StatusUpdate.Attribute(CurHp, 900),
            new StatusUpdate.Attribute(MaxHp, 1000),
        }, hpIsSkillCost: false);

        _entity.Identity.Id = id;
        _harness.World.RegisterNpc(_entity);

        Assert.AreEqual(900, (int)_entity.Status.GetHp());
        Assert.AreEqual(1000, _entity.Stats.MaxHp);
    }

    [Test]
    public void Pump_stale_StatusUpdate_dropped_after_EntityDespawn_barrier()
    {
        const ulong entity = 42;
        var pump = new NetMainThreadPump();
        int appliedHp = -1;

        var oldHp = new StatusUpdateNetMsg
        {
            EntityValue = entity,
            AttributeIds = new[] { CurHp },
            Values = new[] { 10 },
        };
        var oldAnchor = new ZoneApplyPacket { Opcode = NetOpcode.StatusUpdate, Body = oldHp };
        pump.Post(
            () =>
            {
                var body = (StatusUpdateNetMsg)oldAnchor.Body;
                appliedHp = body.Values[0];
            },
            NetOpcode.StatusUpdate,
            oldHp,
            oldAnchor);

        pump.Post(() => { }, NetOpcode.EntityDespawn, new EntityDespawnMsg { EntityValue = entity });

        var newHp = new StatusUpdateNetMsg
        {
            EntityValue = entity,
            AttributeIds = new[] { CurHp },
            Values = new[] { 99 },
        };
        var newAnchor = new ZoneApplyPacket { Opcode = NetOpcode.StatusUpdate, Body = newHp };
        int newApplied = -1;
        pump.Post(
            () => { newApplied = ((StatusUpdateNetMsg)newAnchor.Body).Values[0]; },
            NetOpcode.StatusUpdate,
            newHp,
            newAnchor);

        while (pump.Depth > 0)
            pump.DrainFrame();

        Assert.AreEqual(-1, appliedHp);
        Assert.AreEqual(99, newApplied);
    }

    [Test]
    public void Pump_stale_StatusUpdate_stays_dropped_after_ResetDespawnBarriers()
    {
        const ulong entity = 11;
        var pump = new NetMainThreadPump();
        int appliedHp = -1;

        var staleHp = new StatusUpdateNetMsg
        {
            EntityValue = entity,
            AttributeIds = new[] { CurHp },
            Values = new[] { 22 },
        };
        var staleAnchor = new ZoneApplyPacket { Opcode = NetOpcode.StatusUpdate, Body = staleHp };
        pump.Post(
            () => { appliedHp = ((StatusUpdateNetMsg)staleAnchor.Body).Values[0]; },
            NetOpcode.StatusUpdate,
            staleHp,
            staleAnchor);

        pump.Post(() => { }, NetOpcode.EntityDespawn, new EntityDespawnMsg { EntityValue = entity });
        pump.ResetDespawnBarriers();

        while (pump.Depth > 0)
            pump.DrainFrame();

        Assert.AreEqual(-1, appliedHp);
    }

    [Test]
    public void Pump_StatusUpdate_survives_AttackState_preserve_barrier()
    {
        const ulong target = 7;
        var pump = new NetMainThreadPump();
        int appliedHp = -1;

        var hp = new StatusUpdateNetMsg
        {
            EntityValue = target,
            AttributeIds = new[] { CurHp },
            Values = new[] { 55 },
        };
        var hpAnchor = new ZoneApplyPacket { Opcode = NetOpcode.StatusUpdate, Body = hp };
        pump.Post(
            () => { appliedHp = ((StatusUpdateNetMsg)hpAnchor.Body).Values[0]; },
            NetOpcode.StatusUpdate,
            hp,
            hpAnchor);
        pump.Post(
            () => { },
            NetOpcode.AttackState,
            new AttackStateMsg { AttackerValue = 8, TargetValue = target });

        while (pump.Depth > 0)
            pump.DrainFrame();

        Assert.AreEqual(55, appliedHp);
    }

    [Test]
    public void Failed_expected_spawn_clears_table()
    {
        int id = 1234;
        _harness.Apply.NoteExpectedSpawn(id);
        _harness.Apply.TryDeferStatusUntilSpawned(id, new List<StatusUpdate.Attribute>
        {
            new StatusUpdate.Attribute(CurHp, 50),
        }, hpIsSkillCost: false);
        _harness.Apply.CancelNpcSpawnRetry(id);
        Assert.IsFalse(_harness.Apply.IsExpectedSpawn(id));
    }
}