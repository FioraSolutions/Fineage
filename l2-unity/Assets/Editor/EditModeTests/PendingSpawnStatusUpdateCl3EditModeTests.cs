using System.Collections.Generic;
using System.Reflection;
using System.Threading;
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

    [SetUp]
    public void SetUp()
    {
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
        _apply = new WorldPacketApply(null, null, null, null, new MonsterWorldApply(actions), null, _manager, null, null);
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
        if (_entity != null)
            Object.DestroyImmediate(_entity.gameObject);
        Object.DestroyImmediate(_worldGo);
        Object.DestroyImmediate(_mgrGo);
    }

    [Test]
    public void Crowd_200_latest_hp_after_real_budget_spawn_and_elapsed_wait()
    {
        const int count = 200;
        const int baseId = 50_000;
        var finalHp = new Dictionary<int, int>(count);

        for (int i = 0; i < count; i++)
        {
            int id = baseId + i;
            int hp = 1000 + i;
            finalHp[id] = hp;
            _apply.NoteExpectedSpawn(id);
            _apply.TryDeferStatusUntilSpawned(id, new List<StatusUpdate.Attribute>
            {
                new StatusUpdate.Attribute(CurHp, hp),
            }, hpIsSkillCost: false);
        }

        Thread.Sleep(160);

        int spawned = 0;
        int frame = 0;
        while (spawned < count && frame < 500)
        {
            SpawnFrameBudget.BeginFrame();
            for (int b = 0; b < SpawnFrameBudget.MaxSpawnsPerFrame && spawned < count; b++)
            {
                int id = baseId + spawned;
                _entities.RegisterNpc(id, MakeMob(id));
                _apply.OnEntityRegistered(id);
                spawned++;
            }

            frame++;
        }

        Assert.AreEqual(count, spawned, "spawn budget should drain 200 entities within frame cap");

        for (int i = 0; i < count; i++)
        {
            int id = baseId + i;
            Entity e = _entities.GetOrNull(id);
            Assert.NotNull(e, "id=" + id);
            Assert.AreEqual(finalHp[id], (int)e.Status.GetHp(), "id=" + id);
        }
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

        _entities.RegisterNpc(id, _entity);
        _entity.Identity.Id = id;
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

        _world.RegisterNpc(_entity);
        _entity.Identity.Id = id;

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

        _world.RegisterNpc(_entity);
        _entity.Identity.Id = id;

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
}