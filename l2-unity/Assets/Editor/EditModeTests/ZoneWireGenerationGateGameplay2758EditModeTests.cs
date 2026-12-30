using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>#2758 CL-4b: wire-gen ordering and real apply outcomes (HP, death, attack swing).</summary>
public sealed class ZoneWireGenerationGateGameplay2758EditModeTests
{
    const int CurHp = (int)StatusUpdate.AttributeType.CUR_HP;
    const BindingFlags Inst = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    PendingSpawnCl3EditModeWorldHarness _harness;
    NetSession _session;
    PacketApplyQueue _previousQueue;
    GameObject _sessionGo;

    [SetUp]
    public void SetUp()
    {
        ZoneWireEntityRegistry.Clear();
        ZoneWireGenerationDropLog.Reset();
        _harness = new PendingSpawnCl3EditModeWorldHarness();
        _previousQueue = (PacketApplyQueue)typeof(QueueApplyIncomingPacketServices)
            .GetField("_applyQueue", BindingFlags.Static | BindingFlags.NonPublic)
            ?.GetValue(null);
        QueueApplyIncomingPacketServices.Bind(applyQueue: _harness.ApplyQueue);
        LocatorApplyIncomingPacketServices.Bind(gameWorld: _harness.World, worldApply: _harness.Apply);
        _sessionGo = new GameObject("wire-gen-gameplay-session");
        _session = _sessionGo.AddComponent<NetSession>();
    }

    [TearDown]
    public void TearDown()
    {
        QueueApplyIncomingPacketServices.Bind(applyQueue: _previousQueue);
        LocatorApplyIncomingPacketServices.Bind(gameWorld: null, worldApply: null);
        if (_sessionGo != null)
            UnityEngine.Object.DestroyImmediate(_sessionGo);
        _harness?.Dispose();
        ZoneWireEntityRegistry.Clear();
    }

    static EntitySpawnMsg RemotePlayerSpawn(int objectId, uint generation, int maxHp = 1000)
    {
        return new EntitySpawnMsg
        {
            EntityValue = (ulong)objectId,
            EntityGeneration = generation,
            Kind = EntityKindNet.Player,
            IsSelf = false,
            Name = "Peer",
            ClassId = (int)ClassId.FIGHTER,
            Race = (int)CharacterRace.Human,
            Sex = 0,
            MaxHp = maxHp,
            PAtkSpd = 300,
            MAtkSpd = 333,
            RunSpeed = 120f,
            WalkSpeed = 48f,
            Rhand = 0,
            Lhand = 0,
        };
    }

    static EntitySpawnMsg SelfPlayerSpawn(int objectId, uint generation, int maxHp = 1000)
    {
        EntitySpawnMsg spawn = RemotePlayerSpawn(objectId, generation, maxHp);
        spawn.IsSelf = true;
        return spawn;
    }

    void ApplyStatusUpdate(int objectId, uint generation, int curHp)
    {
        var status = new StatusUpdateNetMsg
        {
            EntityValue = (ulong)objectId,
            EntityGeneration = generation,
            AttributeIds = new[] { CurHp },
            Values = new[] { curHp },
        };
        typeof(NetSession).GetMethod("ApplyStatusUpdate", Inst).Invoke(_session, new object[] { status });
    }

    [Test]
    public void Remote_player_spawn_registers_wire_before_StatusUpdate_applies_hp_after_char_spawn()
    {
        LogAssert.NoUnexpectedReceived();
        const int id = 96_001;
        const uint gen = 8;
        const int authoritativeHp = 633;

        _harness.Manager.WorldSpawnReady = false;
        ZoneWireEntityRegistry.Clear();

        EntitySpawnMsg spawn = RemotePlayerSpawn(id, gen);
        typeof(NetSession).GetMethod("ApplyEntitySpawn", Inst).Invoke(_session, new object[] { spawn });
        Assert.IsTrue(ZoneWireEntityRegistry.TryGetCurrentHandle(id, out WireEntityHandle registered));
        Assert.AreEqual(gen, registered.WireGeneration,
            "ApplyRemotePlayerSpawn must NoteWirePresence before CharInfo is queued");

        ApplyStatusUpdate(id, gen, authoritativeHp);
        _harness.DeferredPump.Drain();

        _harness.Manager.WorldSpawnReady = true;
        SpawnFrameBudget.ForceResetFrameCountersForEditModeTests();
        _harness.PumpDeferredApplyAndSpawnBudgetFrames();

        Entity user = _harness.Entities.GetOrNull(id);
        Assert.NotNull(user, "remote CharInfo must spawn the user entity");
        Assert.AreEqual(authoritativeHp, (int)user.Status.GetHp());
    }

    [Test]
    public void Self_player_spawn_registers_wire_before_StatusUpdate_flushes_hp_on_player_register()
    {
        LogAssert.NoUnexpectedReceived();
        const int id = 96_002;
        const uint gen = 5;
        const int authoritativeHp = 512;

        IZoneTransport previousTransport = ZoneCommands.Transport;
        var transport = new RecordingZoneTransport { SessionObjectId = id };
        ZoneCommands.Bind(transport);

        GameObject gmGo = new GameObject("self-spawn-gm");
        GameManager gm = gmGo.AddComponent<GameManager>();
        gm.WorldSpawnReady = true;
        GamePacketServices.Bind(gameWorld: _harness.World, manager: gm, animations: null);

        try
        {
            ZoneWireEntityRegistry.Clear();
            EntitySpawnMsg spawn = SelfPlayerSpawn(id, gen);
            typeof(NetSession).GetMethod("ApplyEntitySpawn", Inst).Invoke(_session, new object[] { spawn });

            Assert.AreEqual(id, _session.SessionObjectId);
            Assert.IsTrue(ZoneWireEntityRegistry.TryGetCurrentHandle(id, out WireEntityHandle registered));
            Assert.AreEqual(gen, registered.WireGeneration,
                "self EntitySpawn must NoteWirePresence immediately after SessionObjectId");

            _harness.Apply.NoteExpectedSpawn(id);
            ApplyStatusUpdate(id, gen, authoritativeHp);

            var playerGo = new GameObject("local-player-wire-gen");
            var player = playerGo.AddComponent<PlayerEntity>();
            player.Identity = new EntityIdentity { Id = id };
            player.Status = new Status();
            player.Stats = new Stats { MaxHp = 1000 };
            _harness.Entities.RegisterPlayer(id, player);
            _harness.Apply.OnEntityRegistered(id);

            Assert.AreEqual(authoritativeHp, (int)player.Status.GetHp());
            UnityEngine.Object.DestroyImmediate(playerGo);
        }
        finally
        {
            GamePacketServices.Bind(gameWorld: _harness.World, manager: _harness.Manager, animations: null);
            ZoneCommands.Unbind();
            if (previousTransport != null)
                ZoneCommands.Bind(previousTransport);
            UnityEngine.Object.DestroyImmediate(gmGo);
        }
    }

    [Test]
    public void EntityDie_current_generation_marks_spawned_mob_dead()
    {
        const int id = 96_003;
        const uint gen = 3;

        ZoneWireEntityRegistry.NoteWirePresence(id, gen);
        ZoneWireEntityRegistry.NoteLocalInstanceBound(id);

        var mobGo = new GameObject("die-mob");
        var mob = mobGo.AddComponent<MonsterEntity>();
        mob.Identity = new EntityIdentity { Id = id };
        mob.Status = new Status();
        mob.Status.SetHp(100);
        _harness.Entities.RegisterNpc(id, mob);
        _harness.Apply.OnEntityRegistered(id);

        var die = new EntityDieMsg { EntityValue = (ulong)id, EntityGeneration = gen };
        typeof(NetSession).GetMethod("ApplyEntityDie", Inst).Invoke(_session, new object[] { die });
        _harness.DeferredPump.Drain();

        Assert.IsTrue(mob.IsDead());
        UnityEngine.Object.DestroyImmediate(mobGo);
    }

    [Test]
    public void AttackState_stale_primary_target_swings_without_miss_or_damage_to_reused_target_id()
    {
        const int attacker = 96_010;
        const int target = 96_011;
        const uint attackerGen = 2;
        const uint targetGen = 5;

        ZoneWireEntityRegistry.Clear();
        ZoneWireEntityRegistry.NoteWirePresence(attacker, attackerGen);
        ZoneWireEntityRegistry.NoteWirePresence(target, targetGen);
        ZoneWireEntityRegistry.NoteLocalInstanceBound(attacker);
        ZoneWireEntityRegistry.NoteLocalInstanceBound(target);

        StaleTargetAttackFixture fx = null;
        try
        {
            fx = new StaleTargetAttackFixture(attacker, target);
            var attack = new AttackStateMsg
            {
                AttackerValue = (ulong)attacker,
                AttackerGeneration = attackerGen,
                TargetValue = (ulong)target,
                TargetGeneration = targetGen - 1,
                Damage = 120,
                Flags = 0x80,
            };

            fx.ApplyAttackState(attack);
            Assert.NotNull(fx.LastPacket);
            Assert.AreEqual(0, fx.LastPacket.TargetId);
            Assert.AreEqual(0, fx.LastPacket.Damage);
            Assert.IsFalse(fx.LastPacket.FirstHit.isMiss());

            LogAssert.Expect(
                LogType.Error,
                new System.Text.RegularExpressions.Regex("\\[SkillCastSound\\] missing clip .*skill=2039 phase=shot"));
            fx.FireAttackShot(fx.AttackerMob);
            Assert.AreEqual(0, fx.Rec.Count(CombatCueKind.Miss));
            Assert.AreEqual(100, fx.Victim.Status.GetHp());
        }
        finally
        {
            fx?.Dispose();
            ZoneWireEntityRegistry.Clear();
        }
    }

    sealed class RecordingZoneTransport : IZoneTransport
    {
#pragma warning disable 0067
        public event Action OnDisconnected;
#pragma warning restore 0067

        public bool Connected => true;
        public bool HasSession => true;
        public ZoneConnectionState ConnectionState => ZoneConnectionState.Connected;
        public int SessionObjectId { get; set; }
        public bool IsZoneLobbyActive => false;
        public PlayerInfoInterlude PlayerInfo { get; set; }

        public void BeginSession(string account, string password) { }
        public void BeginZoneLobbyRestartToCharacterSelect() { }
        public void NotifyZoneLobbyFrontEndReady() { }
        public void CloseZoneLobbyForRelogin() { }
        public void Disconnect() { }
        public void NotifyDisconnected() { }
        public void ReleaseSessionHost() { }
        public void SendMove(Vector3 fromUnity, Vector3 toUnity) { }

        public bool TrySendGameCommand(INetworkCommand command) => command != null;
    }

    sealed class StaleTargetAttackFixture
    {
        public readonly MonsterEntity AttackerMob;
        public readonly UserEntity Victim;
        public readonly HitManager Hits;
        public readonly CombatPipelineRecorder Rec;

        readonly NetSession _session;
        readonly GameObject _worldGo;
        readonly List<GameObject> _spawned = new List<GameObject>();

        public AttackDto LastPacket;

        public StaleTargetAttackFixture(int attackerId, int targetId)
        {
            Rec = new CombatPipelineRecorder();
            CombatPipelineRuntime.BindPipelineForEditModeTests(
                new CombatEventPipeline(Rec, Rec, () => Rec.Now));

            _worldGo = new GameObject("stale-attack-world");
            World world = _worldGo.AddComponent<World>();
            var entities = new WorldEntityRegistry<Entity>();
            world.GetType().GetField("_entities", Inst).SetValue(world, entities);
            var actions = new EntityActionMachine(null, null, null, null, null);
            var worldApply = new WorldPacketApply(
                null, null, null, null, new MonsterWorldApply(actions), new UserWorldApply(actions), null, null, null);
            WorldApplyPacketServices.Bind(gameWorld: world, worldApply: worldApply);
            ControllerPacketServices.Bind(gameWorld: world);

            AttackerMob = SpawnMonster(entities, attackerId);
            Victim = SpawnUser(entities, targetId);

            GameObject hitsGo = new GameObject("hits");
            Hits = hitsGo.AddComponent<HitManager>();
            typeof(HitManager).GetField("_world", Inst).SetValue(Hits, world);
            HitPacketServices.Bind(hits: Hits);

            GameObject sessionGo = new GameObject("session");
            _session = sessionGo.AddComponent<NetSession>();
            typeof(NetSession).GetField("_combatAttack", Inst)
                .SetValue(_session, new CombatAttackApplyService());
            LocatorApplyIncomingPacketServices.Bind(gameWorld: world, worldApply: worldApply);
        }

        MonsterEntity SpawnMonster(WorldEntityRegistry<Entity> entities, int objectId)
        {
            GameObject go = new GameObject("monster-" + objectId);
            var monster = go.AddComponent<MonsterEntity>();
            monster.Identity = new EntityIdentity { Id = objectId };
            monster.Appearance = new Appearance { CollisionHeight = 24f };
            monster.Status = new Status();
            monster.Status.SetHp(100);
            entities.RegisterNpc(objectId, monster);
            _spawned.Add(go);
            return monster;
        }

        UserEntity SpawnUser(WorldEntityRegistry<Entity> entities, int objectId)
        {
            GameObject go = new GameObject("user-" + objectId);
            var entity = go.AddComponent<UserEntity>();
            entity.Identity = new EntityIdentity { Id = objectId };
            entity.Appearance = new Appearance { CollisionHeight = 24f };
            entity.Status = new Status();
            entity.Status.SetHp(100);
            entities.TryRegisterUser(objectId, entity);
            _spawned.Add(go);
            return entity;
        }

        public void ApplyAttackState(AttackStateMsg msg)
        {
            Rec.Reactions.Clear();
            Rec.Cues.Clear();
            _session.ApplyAttackState(msg);
            LastPacket = CaptureLastRemotePacket();
        }

        AttackDto CaptureLastRemotePacket()
        {
            FieldInfo remote = typeof(HitManager).GetField("_remoteHits", Inst);
            var dict = (IDictionary)remote.GetValue(Hits);
            foreach (DictionaryEntry entry in dict)
            {
                object val = entry.Value;
                PropertyInfo packetProp = val.GetType().GetProperty("Packet", BindingFlags.Instance | BindingFlags.Public);
                return (AttackDto)packetProp.GetValue(val);
            }

            return null;
        }

        public void FireAttackShot(Entity attacker) => Hits.PresentHitAtAttackShot(attacker);

        public void Dispose()
        {
            CombatPipelineRuntime.ClearPipelineForEditModeTests();
            ControllerPacketServices.EditorClearGameWorldBinding();
            LocatorApplyIncomingPacketServices.Bind(gameWorld: null, worldApply: null);
            WorldApplyPacketServices.Bind(gameWorld: null, worldApply: null);
            HitPacketServices.Bind(hits: null);
            if (_session != null)
                UnityEngine.Object.DestroyImmediate(_session.gameObject);
            if (Hits != null)
                UnityEngine.Object.DestroyImmediate(Hits.gameObject);
            foreach (GameObject go in _spawned)
            {
                if (go != null)
                    UnityEngine.Object.DestroyImmediate(go);
            }

            UnityEngine.Object.DestroyImmediate(_worldGo);
        }

        internal sealed class CombatPipelineRecorder : ICombatSoundSink, ICombatReactionSink
        {
            public readonly List<CombatSoundCue> Cues = new List<CombatSoundCue>();
            public readonly List<string> Reactions = new List<string>();
            public float Now;

            public bool Play(CombatSoundCue cue)
            {
                Cues.Add(cue);
                if (cue.Kind == CombatCueKind.Miss && cue.TargetId > 0)
                    Reactions.Add(cue.TargetId + ":miss");
                return true;
            }

            public void ShowHitReaction(object target, int targetId, bool crit, bool shielded) =>
                Reactions.Add(targetId + (crit ? ":crit" : ""));

            public int Count(CombatCueKind kind)
            {
                int n = 0;
                foreach (CombatSoundCue cue in Cues)
                {
                    if (cue.Kind == kind)
                        n++;
                }

                return n;
            }
        }
    }
}