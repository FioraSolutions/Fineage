using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>CL-6: AttackState wire frame → NetSession.ApplyAttackState → HitManager shot presentation.</summary>
public sealed class AttackStateSplashEditModeTests
{
    const int AttackerId = 972001;
    const int PrimaryId = 972002;
    const int SplashB = 972003;
    const int SplashC = 972004;
    const int GoneId = 972099;
    const int UnknownSplash = 972777;

    const byte FlagCrit = 0x20;
    const byte FlagMiss = 0x80;
    const byte FlagSoulshot = 0x10;

    /// <summary>Matches <see cref="SplashSwing"/> AttackState wire generations (post-EntitySpawn registry row).</summary>
    const uint WireGen = 1;

    static readonly BindingFlags Inst = BindingFlags.Instance | BindingFlags.NonPublic;

    SplashFixture _fx;

    [SetUp]
    public void SetUp()
    {
        ZoneWireEntityRegistry.Clear();
        _fx = new SplashFixture();
    }

    [TearDown]
    public void TearDown()
    {
        _fx?.Dispose();
        _fx = null;
        ZoneWireEntityRegistry.Clear();
    }

    [Test]
    public void Polearm_splash_three_victims_soulshot_charge_impact_sound_once()
    {
        AudioClip stub = AudioClip.Create("splash-soulshot-impact-stub", 4410, 1, 44100, false);
        int chargeImpactClipPlays = 0;
        System.Func<string, AudioClip> prevLoad = InterludeSfxBridge.LoadClip;
        System.Action<AudioClip, Vector3, AudioCategory, float, bool, int, int> prevAt = InterludeSfxBridge.PlayClipAt;
        System.Action<AudioClip, Vector3, AudioCategory, float, bool, int, int, float> prevAtRanged =
            InterludeSfxBridge.PlayClipAtRanged;
        InterludeSfxBridge.LoadClip = _ => stub;
        System.Action<AudioClip> countStub = clip =>
        {
            if (clip == stub)
                chargeImpactClipPlays++;
        };
        InterludeSfxBridge.PlayClipAt = (clip, pos, cat, vol, listener, _, _) => countStub(clip);
        InterludeSfxBridge.PlayClipAtRanged = (clip, pos, cat, vol, listener, _, _, _) => countStub(clip);
        try
        {
            WeaponChargePresentation.TestMeleeSoulshotConsumeCount = 0;
            _fx.RegisterUser(SplashB);
            _fx.RegisterUser(SplashC);
            MonsterEntity mob = _fx.SpawnMonster(AttackerId + 20);
            var swing = SplashSwing();
            swing.AttackerValue = (ulong)mob.Identity.Id;
            swing.ExtraHits = new[]
            {
                new AttackHitNet { TargetObjectId = SplashB, Damage = 20, Flags = 0 },
                new AttackHitNet { TargetObjectId = SplashC, Damage = 30, Flags = FlagCrit }
            };
            swing.Damage = 10;
            swing.Flags = FlagSoulshot;

            _fx.ApplyAttackState(swing);
            _fx.HoldHp(_fx.Target, PrimaryId, 70);
            _fx.HoldHp(_fx.User(SplashB), SplashB, 50);
            _fx.HoldHp(_fx.User(SplashC), SplashC, 40);

            _fx.FireAttackShot(mob);
            Assert.AreEqual(1, WeaponChargePresentation.TestMeleeSoulshotConsumeCount,
                "one swing consumes soulshot once, not per splash victim");
            Assert.AreEqual(1, chargeImpactClipPlays,
                "weapon-charge impact shot SFX plays once for the charged swing");
            Assert.AreEqual(3, _fx.Rec.Reactions.Count);
        }
        finally
        {
            InterludeSfxBridge.LoadClip = prevLoad;
            InterludeSfxBridge.PlayClipAt = prevAt;
            InterludeSfxBridge.PlayClipAtRanged = prevAtRanged;
            if (stub != null)
                Object.DestroyImmediate(stub);
        }
    }

    [Test]
    public void Polearm_splash_remote_one_shot_three_victims_one_soulshot_three_reactions()
    {
        _fx.RegisterUser(SplashB);
        _fx.RegisterUser(SplashC);
        MonsterEntity mob = _fx.SpawnMonster(AttackerId + 10);
        var swing = SplashSwing();
        swing.AttackerValue = (ulong)mob.Identity.Id;
        swing.ExtraHits = new[]
        {
            new AttackHitNet { TargetObjectId = SplashB, Damage = 20, Flags = 0 },
            new AttackHitNet { TargetObjectId = SplashC, Damage = 30, Flags = FlagCrit }
        };
        swing.Damage = 10;
        swing.Flags = FlagSoulshot;

        _fx.ApplyAttackState(swing);
        _fx.HoldHp(_fx.Target, PrimaryId, 70);
        _fx.HoldHp(_fx.User(SplashB), SplashB, 50);
        _fx.HoldHp(_fx.User(SplashC), SplashC, 40);

        LogAssert.Expect(
            LogType.Error,
            new Regex("\\[SkillCastSound\\] missing clip .*skill=2039 phase=shot"));
        _fx.FireAttackShot(mob);
        Assert.AreEqual(1, AttackHitPresentation.ShotPlan(_fx.LastPacket).ShotCount);
        Assert.IsTrue(_fx.LastPacket.FirstHit.hasSoulshot());
        Assert.AreEqual(3, _fx.Rec.Reactions.Count);
        Assert.AreEqual(70, _fx.Target.Status.GetHp());
        Assert.AreEqual(50, _fx.User(SplashB).Status.GetHp());
        Assert.AreEqual(40, _fx.User(SplashC).Status.GetHp());
    }

    [Test]
    public void Polearm_splash_local_player_same_shot_plan()
    {
        _fx.RegisterUser(SplashB);
        _fx.RegisterUser(SplashC);
        var swing = SplashSwing();
        swing.AttackerValue = (ulong)_fx.LocalPlayer.Identity.Id;
        swing.ExtraHits = new[]
        {
            new AttackHitNet { TargetObjectId = SplashB, Damage = 5, Flags = 0 },
            new AttackHitNet { TargetObjectId = SplashC, Damage = 6, Flags = 0 }
        };

        _fx.ApplyAttackStateForLocal(swing);
        Assert.AreEqual(3, AttackHitPresentation.CountHits(_fx.LastPacket));
        Assert.AreEqual(1, AttackHitPresentation.ShotPlan(_fx.LastPacket).ShotCount);
        _fx.FireAttackShot(_fx.LocalPlayer);
        Assert.AreEqual(3, _fx.Rec.Reactions.Count);
    }

    [Test]
    public void Primary_miss_splash_hit_with_soulshot_plays_one_consume_flash()
    {
        _fx.RegisterUser(SplashB);
        MonsterEntity mob = _fx.SpawnMonster(AttackerId + 15);
        var swing = SplashSwing();
        swing.AttackerValue = (ulong)mob.Identity.Id;
        swing.Damage = 0;
        swing.Flags = FlagMiss;
        swing.ExtraHits = new[]
        {
            new AttackHitNet { TargetObjectId = SplashB, Damage = 18, Flags = FlagSoulshot }
        };
        WeaponChargePresentation.TestMeleeSoulshotConsumeCount = 0;
        _fx.ApplyAttackState(swing);
        _fx.HoldHp(_fx.User(SplashB), SplashB, 60);
        LogAssert.Expect(
            LogType.Error,
            new Regex("\\[SkillCastSound\\] missing clip .*skill=2039 phase=shot"));
        _fx.FireAttackShot(mob);
        Assert.AreEqual(1, WeaponChargePresentation.TestMeleeSoulshotConsumeCount);
        Assert.AreEqual(2, _fx.Rec.Reactions.Count);
        Assert.AreEqual(1, _fx.Rec.Count(CombatCueKind.Miss));
        Assert.AreEqual(60, _fx.User(SplashB).Status.GetHp());
    }

    [Test]
    public void Mixed_rows_hit_crit_miss_on_distinct_victims()
    {
        _fx.RegisterUser(SplashB);
        MonsterEntity mob = _fx.SpawnMonster(AttackerId + 11);
        var swing = SplashSwing();
        swing.AttackerValue = (ulong)mob.Identity.Id;
        swing.Damage = 15;
        swing.Flags = 0;
        swing.ExtraHits = new[]
        {
            new AttackHitNet { TargetObjectId = SplashB, Damage = 22, Flags = FlagCrit },
            new AttackHitNet { TargetObjectId = SplashC, Damage = 0, Flags = FlagMiss }
        };
        _fx.RegisterUser(SplashC);

        _fx.ApplyAttackState(swing);
        _fx.FireAttackShot(mob);
        Assert.AreEqual(3, _fx.Rec.Reactions.Count);
        Assert.AreEqual(1, _fx.Rec.Count(CombatCueKind.Miss));
        Assert.IsTrue(_fx.Rec.HasImpactCrit());
    }

    [Test]
    public void Missing_splash_victim_releases_hp_without_primary_extra_fx()
    {
        MonsterEntity mob = _fx.SpawnMonster(AttackerId + 12);
        var swing = SplashSwing();
        swing.AttackerValue = (ulong)mob.Identity.Id;
        swing.ExtraHits = new[] { new AttackHitNet { TargetObjectId = GoneId, Damage = 40, Flags = 0 } };
        _fx.ApplyAttackState(swing);
        _fx.HoldHp(_fx.Target, PrimaryId, 55);
        int reactionsBefore = _fx.Rec.Reactions.Count;
        _fx.FireAttackShot(mob);
        Assert.AreEqual(reactionsBefore + 1, _fx.Rec.Reactions.Count, "only primary victim reacts");
        Assert.AreEqual(55, _fx.Target.Status.GetHp());
    }

    [Test]
    public void Dual_attack_two_shots_same_target()
    {
        MonsterEntity mob = _fx.SpawnMonster(AttackerId + 13);
        var swing = SplashSwing();
        swing.AttackerValue = (ulong)mob.Identity.Id;
        swing.ExtraHits = new[] { new AttackHitNet { Damage = 8, Flags = 0 } };
        _fx.ApplyAttackState(swing);
        Assert.AreEqual(2, AttackHitPresentation.ShotPlan(_fx.LastPacket).ShotCount);
        _fx.FireAttackShot(mob);
        _fx.FireAttackShot(mob);
        Assert.AreEqual(2, _fx.Rec.Reactions.Count);
    }

    [Test]
    public void Splash_victim_hp_releases_after_hit_before_die_packet()
    {
        _fx.RegisterUser(SplashB);
        MonsterEntity mob = _fx.SpawnMonster(AttackerId + 14);
        var swing = SplashSwing();
        swing.AttackerValue = (ulong)mob.Identity.Id;
        swing.ExtraHits = new[] { new AttackHitNet { TargetObjectId = SplashB, Damage = 25, Flags = 0 } };
        _fx.ApplyAttackState(swing);
        UserEntity splash = _fx.User(SplashB);
        _fx.HoldHp(splash, SplashB, 30);
        _fx.FireAttackShot(mob);
        Assert.AreEqual(30, splash.Status.GetHp());
        Assert.IsFalse(splash.IsDead());
    }

    [Test]
    public void Attack_state_with_unknown_splash_barrier_does_not_delay_preserve_apply()
    {
        var pump = new NetMainThreadPump();
        bool applied = false;
        var swing = SplashSwing();
        swing.ExtraHits = new[] { new AttackHitNet { TargetObjectId = UnknownSplash, Damage = 1, Flags = 0 } };
        pump.Post(
            () => applied = true,
            NetOpcode.AttackState,
            swing);
        pump.DrainFrame();
        Assert.IsTrue(applied);
    }

    static AttackStateMsg SplashSwing() => new()
    {
        AttackerValue = AttackerId,
        AttackerGeneration = WireGen,
        TargetValue = PrimaryId,
        TargetGeneration = WireGen,
        Damage = 10,
        Flags = 0
    };

    sealed class SplashFixture
    {
        public readonly PlayerEntity LocalPlayer;
        public readonly UserEntity Target;
        public readonly HitManager Hits;
        public readonly CombatPipelineRecorder Rec = new CombatPipelineRecorder();
        public AttackDto LastPacket;

        readonly GameObject _worldGo;
        readonly World _world;
        readonly WorldEntityRegistry<Entity> _entities = new WorldEntityRegistry<Entity>();
        readonly NetSession _session;
        readonly List<GameObject> _spawned = new List<GameObject>();
        readonly CombatFacingService _previousFacing;
        readonly PlayerEntity _previousLocal;
        readonly GameObject _facingGo;

        public SplashFixture()
        {
            _previousFacing = CombatPacketServices.Facing;
            _previousLocal = DomainPacketServices.LocalPlayer;

            CombatPipelineRuntime.BindPipelineForEditModeTests(
                new CombatEventPipeline(Rec, Rec, () => Rec.Now));

            _facingGo = new GameObject("splash-facing");
            CombatFacingService facing = _facingGo.AddComponent<CombatFacingService>();
            typeof(CombatFacingService).GetField("_pawnYaw", Inst)?.SetValue(facing, new L2PawnYaw());
            CombatPacketServices.Bind(facing: facing);

            _worldGo = new GameObject("splash-world");
            _world = _worldGo.AddComponent<World>();
            SetWorldField("_entities", _entities);
            var actions = new EntityActionMachine(null, null, null, null, null);
            MonsterWorldApply monsterApply = new MonsterWorldApply(actions);
            PlayerWorldApply playerApply = new PlayerWorldApply();
            UserWorldApply userApply = new UserWorldApply(actions);
            var worldApply = new WorldPacketApply(
                null, null, playerApply, null, monsterApply, userApply, null, null, null);
            WorldApplyPacketServices.Bind(gameWorld: _world, worldApply: worldApply);
            ControllerPacketServices.Bind(gameWorld: _world);

            LocalPlayer = SpawnPlayer(AttackerId);
            Target = RegisterUser(PrimaryId);
            DomainPacketServices.Bind(localPlayer: LocalPlayer);

            var hitsGo = new GameObject("hits");
            Hits = hitsGo.AddComponent<HitManager>();
            SetHitsField("_world", _world);
            HitPacketServices.Bind(hits: Hits);

            var sessionGo = new GameObject("net-session");
            _session = sessionGo.AddComponent<NetSession>();
            typeof(NetSession).GetField("_combatAttack", Inst)
                .SetValue(_session, new CombatAttackApplyService());

            LocatorApplyIncomingPacketServices.Bind(gameWorld: _world, worldApply: worldApply);
        }

        public UserEntity User(int id) => _entities.GetOrNull(id) as UserEntity;

        public UserEntity RegisterUser(int id)
        {
            UserEntity u = SpawnUser(id);
            return u;
        }

        public MonsterEntity SpawnMonster(int objectId)
        {
            var go = new GameObject("monster-" + objectId);
            var monster = go.AddComponent<MonsterEntity>();
            monster.Identity = new EntityIdentity { Id = objectId };
            monster.Appearance = new Appearance { CollisionHeight = 24f };
            monster.Status = new Status();
            monster.Status.SetHp(100);
            _entities.RegisterNpc(objectId, monster);
            NoteWireSpawn(objectId);
            _spawned.Add(go);
            return monster;
        }

        PlayerEntity SpawnPlayer(int objectId)
        {
            var go = new GameObject("player-" + objectId);
            var player = go.AddComponent<PlayerEntity>();
            player.Identity = new EntityIdentity { Id = objectId };
            player.Appearance = new Appearance { CollisionHeight = 24f };
            player.Status = new Status();
            player.Status.SetHp(100);
            _entities.RegisterPlayer(objectId, player);
            NoteWireSpawn(objectId);
            _spawned.Add(go);
            return player;
        }

        UserEntity SpawnUser(int objectId)
        {
            var go = new GameObject("user-" + objectId);
            var entity = go.AddComponent<UserEntity>();
            entity.Identity = new EntityIdentity { Id = objectId };
            entity.Appearance = new Appearance { CollisionHeight = 24f };
            entity.Status = new Status();
            entity.Status.SetHp(100);
            _entities.TryRegisterUser(objectId, entity);
            NoteWireSpawn(objectId);
            _spawned.Add(go);
            return entity;
        }

        static void NoteWireSpawn(int objectId)
        {
            ZoneWireEntityRegistry.NoteWirePresence(objectId, WireGen);
            ZoneWireEntityRegistry.NoteLocalInstanceBound(objectId);
        }

        public void ApplyAttackState(AttackStateMsg msg)
        {
            DeferredTargetHp.ClearAll();
            Rec.Reactions.Clear();
            Rec.Cues.Clear();
            _session.ApplyAttackState(msg);
            LastPacket = CaptureLastRemotePacket();
        }

        public void ApplyAttackStateForLocal(AttackStateMsg msg)
        {
            DeferredTargetHp.ClearAll();
            Rec.Reactions.Clear();
            Hits.FlushRemoteMeleeHit(LocalPlayer);
            byte[] frame = NetCodec.EncodeAttackState(msg);
            AttackStateMsg decoded = NetCodec.DecodeAttackState(frame);
            var dto = new AttackDto();
            dto.InitFromNet(
                (int)decoded.AttackerValue,
                (int)decoded.TargetValue,
                decoded.Damage,
                decoded.Flags,
                decoded.AttackerX, decoded.AttackerY, decoded.AttackerZ,
                decoded.TargetX, decoded.TargetY, decoded.TargetZ);
            dto.SetHitList(AttackHitListBuild.FromAttackState(decoded));
            LastPacket = dto;
            Hits.RememberLocalAttack(dto);
        }

        AttackDto CaptureLastRemotePacket()
        {
            FieldInfo remote = typeof(HitManager).GetField("_remoteHits", Inst);
            var dict = (IDictionary)remote.GetValue(Hits);
            PropertyInfo packetProp = null;
            foreach (DictionaryEntry entry in dict)
            {
                object val = entry.Value;
                packetProp ??= val.GetType().GetProperty("Packet", BindingFlags.Instance | BindingFlags.Public);
                return (AttackDto)packetProp.GetValue(val);
            }

            return null;
        }

        public void HoldHp(Entity entity, int id, int hpAfterHit) =>
            DeferredTargetHp.TryHoldHpDrop(entity, id, hpAfterHit, 0f);

        public void FireAttackShot(Entity attacker) => Hits.PresentHitAtAttackShot(attacker);

        void SetWorldField(string name, object value) =>
            typeof(World).GetField(name, Inst).SetValue(_world, value);

        void SetHitsField(string name, object value) =>
            typeof(HitManager).GetField(name, Inst).SetValue(Hits, value);

        public void Dispose()
        {
            CombatPacketServices.Bind(facing: _previousFacing);
            DomainPacketServices.Bind(localPlayer: _previousLocal);
            ControllerPacketServices.EditorClearGameWorldBinding();
            LocatorApplyIncomingPacketServices.Bind(gameWorld: null, worldApply: null);
            WorldApplyPacketServices.Bind(gameWorld: null, worldApply: null);
            HitPacketServices.Bind(hits: null);
            CombatPipelineRuntime.ClearPipelineForEditModeTests();
            DeferredTargetHp.ClearAll();
            if (_facingGo != null)
                Object.DestroyImmediate(_facingGo);
            Object.DestroyImmediate(_session.gameObject);
            Object.DestroyImmediate(Hits.gameObject);
            Object.DestroyImmediate(LocalPlayer.gameObject);
            foreach (GameObject go in _spawned)
            {
                if (go != null)
                    Object.DestroyImmediate(go);
            }

            Object.DestroyImmediate(_worldGo);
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

            public bool HasImpactCrit()
            {
                foreach (CombatSoundCue cue in Cues)
                {
                    if (cue.Kind == CombatCueKind.ImpactCrit)
                        return true;
                }

                return false;
            }
        }
    }
}