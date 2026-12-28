using System.Collections.Generic;
using System.Reflection;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;

/// <summary>CL-3 (#2758): StatusUpdate while spawn is budget- or async-deferred.</summary>
public sealed class PendingSpawnStatusUpdateCl3EditModeTests
{
    const int CurHp = (int)StatusUpdate.AttributeType.CUR_HP;
    const int MaxHp = (int)StatusUpdate.AttributeType.MAX_HP;
    const int CurMp = (int)StatusUpdate.AttributeType.CUR_MP;

    GameObject _worldGo;
    GameObject _mgrGo;
    World _world;
    WorldEntityRegistry<Entity> _entities;
    WorldCombat _combat;
    WorldPacketApply _apply;
    MonsterEntity _entity;
    GameManager _manager;
    DeferredApplyPump _deferredPump;
    PacketApplyQueue _applyQueue;

    [SetUp]
    public void SetUp()
    {
        StorageNpc.getInstance().ClearKnownlist();
        _entities = new WorldEntityRegistry<Entity>();
        _mgrGo = new GameObject("gm");
        _manager = _mgrGo.AddComponent<GameManager>();
        _manager.WorldSpawnReady = true;

        _worldGo = new GameObject("world");
        _world = _worldGo.AddComponent<World>();
        _combat = _worldGo.AddComponent<WorldCombat>();
        Inject(_world, "_entities", _entities);
        Inject(_world, "_worldCombat", _combat);
        Inject(_world, "_eventQueue", new InlineEventQueue());

        var mobGo = new GameObject("mob");
        _entity = mobGo.AddComponent<MonsterEntity>();
        _entity.Identity = new EntityIdentity { Id = 42, Name = "mob" };
        _entity.Status = new Status();
        _entity.Stats = new Stats();

        EntityActionMachine actions = new EntityActionMachine(null, null, null, null, null);
        EntityActionPacketServices.Bind(actions: actions);
        _deferredPump = new DeferredApplyPump();
        _applyQueue = new PacketApplyQueue(_deferredPump);
        _apply = new WorldPacketApply(null, null, null, null, new MonsterWorldApply(actions), null, _manager, _applyQueue, null);
        Inject(_world, "_worldApply", _apply);
        WorldApplyPacketServices.Bind(gameWorld: _world, manager: _manager, worldApply: _apply);
        ControllerPacketServices.Bind(gameWorld: _world);
    }

    [TearDown]
    public void TearDown()
    {
        EntityActionPacketServices.Bind(actions: null);
        WorldApplyPacketServices.Bind(gameWorld: null, manager: null, worldApply: null);
        ControllerPacketServices.EditorClearGameWorldBinding();
        StorageNpc.getInstance().ClearKnownlist();
        if (_entity != null)
            UnityEngine.Object.DestroyImmediate(_entity.gameObject);
        UnityEngine.Object.DestroyImmediate(_worldGo);
        UnityEngine.Object.DestroyImmediate(_mgrGo);
    }

    [Test]
    public void Knownlist_200_in_StorageNpc_flush_budget_defer_newer_StatusUpdate_and_real_spawn_starts()
    {
        const int count = 200;
        const int baseId = 50_000;
        const int staleHp = 400;
        const int maxHp = 2000;
        var finalHp = new Dictionary<int, int>(count);
        StorageNpc storage = StorageNpc.getInstance();

        for (int i = 0; i < count; i++)
        {
            int id = baseId + i;
            NpcInfoDto npc = BuildNpcInfo(id, maxHp, staleHp);
            storage.AddNpcInfo(npc);
            _apply.OnNpcInfoWireApplied(npc);
        }

        for (int i = 0; i < count; i++)
        {
            Assert.IsTrue(_apply.IsExpectedSpawn(baseId + i), "knownlist row must mark expected before flush");
        }

        SpawnFrameBudget.BeginFrame();
        _apply.FlushKnownlist();
        Assert.AreEqual(SpawnFrameBudget.MaxSpawnsPerFrame, SpawnFrameBudget.Spawned, "flush must start only budgeted spawns");

        for (int i = 0; i < count; i++)
        {
            int id = baseId + i;
            int hp = 1000 + i;
            finalHp[id] = hp;
            _apply.TryDeferStatusUntilSpawned(id, new List<StatusUpdate.Attribute>
            {
                new StatusUpdate.Attribute(CurHp, hp),
            }, hpIsSkillCost: false);
        }

        int totalSpawnStarts = SpawnFrameBudget.Spawned;
        int frame = 0;
        while (totalSpawnStarts < count && frame < 500)
        {
            _deferredPump.Drain();
            SpawnFrameBudget.BeginFrame();
            _deferredPump.Drain();
            totalSpawnStarts += SpawnFrameBudget.Spawned;
            frame++;
        }

        Assert.AreEqual(count, totalSpawnStarts, "every knownlist mob must get an UpdateNpc spawn start");

        for (int i = 0; i < count; i++)
        {
            int id = baseId + i;
            if (_entities.GetOrNull(id) == null)
            {
                _entities.RegisterNpc(id, MakeMob(id));
                _apply.OnEntityRegistered(id);
            }
        }

        for (int i = 0; i < count; i++)
        {
            int id = baseId + i;
            Entity e = _entities.GetOrNull(id);
            Assert.NotNull(e, "id=" + id);
            Assert.AreEqual(finalHp[id], (int)e.Status.GetHp(), "id=" + id);
        }
    }

    [Test]
    public void UpdateNpc_retry_does_not_remerge_stale_npc_presence_after_wire_apply()
    {
        const int id = 50_001;
        NpcInfoDto stale = BuildNpcInfo(id, maxHp: 2000, curHp: 400);
        _apply.OnNpcInfoWireApplied(stale);

        SpawnFrameBudget.BeginFrame();
        for (int i = 0; i < SpawnFrameBudget.MaxSpawnsPerFrame; i++)
            _apply.UpdateNpc(BuildNpcInfo(60_000 + i, maxHp: 2000, curHp: 100));

        _apply.UpdateNpc(stale);
        Assert.Greater(_deferredPump.PendingCount, 0);

        const int newerHp = 876;
        _apply.TryDeferStatusUntilSpawned(id, new List<StatusUpdate.Attribute>
        {
            new StatusUpdate.Attribute(CurHp, newerHp),
        }, hpIsSkillCost: false);

        SpawnFrameBudget.BeginFrame();
        _deferredPump.Drain();

        _entities.RegisterNpc(id, MakeMob(id));
        _apply.OnEntityRegistered(id);
        Assert.AreEqual(newerHp, (int)_entities.GetOrNull(id).Status.GetHp());
    }

    [Test]
    public void Repeated_NpcInfo_updates_presence_hp_without_dropping_other_attributes()
    {
        int id = 77;
        _apply.NoteExpectedSpawn(id);
        _apply.TryDeferStatusUntilSpawned(id, new List<StatusUpdate.Attribute>
        {
            new StatusUpdate.Attribute(CurMp, 333),
        }, hpIsSkillCost: false);

        var first = BuildNpcInfo(id, maxHp: 500, curHp: 400);
        var second = BuildNpcInfo(id, maxHp: 600, curHp: 450);
        _apply.MergePendingPresenceFromNpc(first);
        _apply.MergePendingPresenceFromNpc(second);

        _entity.Identity.Id = id;
        _entities.RegisterNpc(id, _entity);
        _apply.OnEntityRegistered(id);

        Assert.AreEqual(450, (int)_entity.Status.GetHp());
        Assert.AreEqual(600, _entity.Stats.MaxHp);
        Assert.AreEqual(333, (int)_entity.Status.GetMp());
    }

    [Test]
    public void Hp_zero_then_Die_before_spawn_leaves_mob_dead_after_flush()
    {
        int id = 88;
        _apply.NoteExpectedSpawn(id);
        _apply.TryDeferStatusUntilSpawned(id, new List<StatusUpdate.Attribute>
        {
            new StatusUpdate.Attribute(CurHp, 0),
        }, hpIsSkillCost: false);
        _apply.Die(DieDto.FromZoneWire(id));

        _entity.Identity.Id = id;
        _world.RegisterNpc(_entity);

        Assert.IsTrue(_entity.GetDead());
        Assert.AreEqual(0, (int)_entity.Status.GetHp());
    }

    [Test]
    public void Max_hp_rises_before_cur_hp_on_flush()
    {
        int id = 99;
        _apply.NoteExpectedSpawn(id);
        _apply.TryDeferStatusUntilSpawned(id, new List<StatusUpdate.Attribute>
        {
            new StatusUpdate.Attribute(CurHp, 900),
            new StatusUpdate.Attribute(MaxHp, 1000),
        }, hpIsSkillCost: false);

        _entity.Identity.Id = id;
        _world.RegisterNpc(_entity);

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

        Assert.AreEqual(-1, appliedHp, "pre-despawn coalesce must not apply after despawn barrier");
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
        _apply.NoteExpectedSpawn(id);
        _apply.TryDeferStatusUntilSpawned(id, new List<StatusUpdate.Attribute>
        {
            new StatusUpdate.Attribute(CurHp, 50),
        }, hpIsSkillCost: false);
        _apply.CancelNpcSpawnRetry(id);
        Assert.IsFalse(_apply.IsExpectedSpawn(id));
    }

    static MonsterEntity MakeMob(int id)
    {
        var go = new GameObject("mob_" + id);
        var mob = go.AddComponent<MonsterEntity>();
        mob.Identity = new EntityIdentity { Id = id };
        mob.Status = new Status();
        mob.Stats = new Stats();
        return mob;
    }

    static NpcInfoDto BuildNpcInfo(int id, int maxHp, int curHp)
    {
        var identity = new EntityIdentity { Id = id };
        var stats = new Stats { MaxHp = maxHp, MaxMp = 100 };
        var status = new NpcStatusInterlude();
        status.SetHp(curHp);
        status.SetMp(50);
        return NpcInfoDto.FromKnownlist(identity, status, stats, appearance: null);
    }

    static void Inject(object target, string fieldName, object value)
    {
        FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        field.SetValue(target, value);
    }

    sealed class InlineEventQueue : IEventQueue
    {
        public void QueueEvent(System.Action action) => action();
    }

    sealed class DeferredApplyPump : IMainThreadApplyPump
    {
        readonly List<System.Action> _pending = new List<System.Action>();

        public int PendingCount => _pending.Count;

        public void QueueOnMainThread(System.Action action)
        {
            if (action != null)
                _pending.Add(action);
        }

        public void Drain()
        {
            if (_pending.Count == 0)
                return;

            System.Action[] batch = _pending.ToArray();
            _pending.Clear();
            for (int i = 0; i < batch.Length; i++)
                batch[i]();
        }
    }
}