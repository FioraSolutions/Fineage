using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>#3053 PR1 (A+B): spell vs melee pipeline split and weapon-charge audio phases via packet paths.</summary>
public sealed class WeaponCharge3053Pr1EditModeTests
{
    const int SummonId = 610_031;
    const int TargetA = 610_101;
    const int TargetB = 610_102;
    const int TargetC = 610_103;
    const int PlayerId = 610_001;
    const int AttackerId = 610_050;
    const byte FlagSoulshot = 0x10;
    const int NpcStrike = 4032;
    const int Hurricane = 1239;

    static readonly BindingFlags Inst = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly AudioClip StubClip = AudioClip.Create("weapon-charge-pr1-stub", 4410, 1, 44100, false);
    static readonly Regex AttachFailure =
        new Regex("\\[WeaponCharge\\] cannot attach", RegexOptions.Compiled);

    int _castPlays;
    int _shotPlays;
    Func<string, AudioClip> _prevLoad;

    [OneTimeSetUp]
    public void BindSkillgrp() => EditModeSkillgrp.Bind();

    [SetUp]
    public void BindAudioCounters()
    {
        _castPlays = 0;
        _shotPlays = 0;
        WeaponChargeSkillPlayback.TestActivationPlayCount = 0;
        WeaponChargeSkillPlayback.TestLastImpactSkillId = 0;
        WeaponChargePresentation.TestMeleeSoulshotConsumeCount = 0;
        _prevLoad = InterludeSfxBridge.LoadClip;
        InterludeSfxBridge.LoadClip = path =>
        {
            if (path != null)
            {
                if (path.IndexOf("cast", StringComparison.OrdinalIgnoreCase) >= 0)
                    _castPlays++;
                if (path.IndexOf("shot", StringComparison.OrdinalIgnoreCase) >= 0)
                    _shotPlays++;
            }

            return StubClip;
        };
    }

    [TearDown]
    public void RestoreAudio()
    {
        InterludeSfxBridge.LoadClip = _prevLoad;
    }

    [Test]
    public void Beast_charge_activation_cast_only_via_playback()
    {
        MonsterEntity summon = SummonAt(SummonId, Vector3.up * 2f);
        try
        {
            ArmBeastSoulshotAlias(summon, summon.transform.position + Vector3.up);
            MagicSkillUseDto dto = BeastChargeFromNet(2033);
            WeaponChargeSkillPlayback.Play(ControllerPacketServices.Effects, summon, dto);
            Assert.AreEqual(1, WeaponChargeSkillPlayback.TestActivationPlayCount);
            Assert.AreEqual(0, WeaponChargeSkillPlayback.TestLastImpactSkillId);
            Assert.Greater(_castPlays, 0, "activation must play cast token");
            Assert.AreEqual(0, _shotPlays, "activation must not play shot token");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(summon.gameObject);
        }
    }

    [Test]
    public void Physical_summon_skill_with_soulshot_rows_weapon_impact_once()
    {
        using Pr1HitFixture fx = NewHitFixture();
        MonsterEntity summon = fx.SpawnMonster(SummonId);
        ArmBeastSoulshotAlias(summon, summon.transform.position + Vector3.up);
        EntityActionSkill.TryApplyWeaponCharge(summon, BeastChargeFromNet(2033));
        Hit[] rows = { new Hit(TargetA, 40, FlagSoulshot) };
        WeaponChargePresentation.TestMeleeSoulshotConsumeCount = 0;
        fx.ResetRecorder();
        fx.Hits.ApplySkillHitRows(summon, NpcStrike, 1, rows);
        Assert.AreEqual(SkillHitPresentation.WeaponStrike, SkillHitPresentationResolver.Resolve(summon, NpcStrike, 1, out _));
        Assert.GreaterOrEqual(fx.Rec.WeaponImpactCount(), 1);
        Assert.AreEqual(1, WeaponChargePresentation.TestMeleeSoulshotConsumeCount);
        Assert.AreEqual(WeaponChargeAudioPhase.MeleeImpactConsume, WeaponChargeSkillPlayback.TestLastImpactPhase);
    }

    [Test]
    public void Physical_summon_skill_without_charge_no_melee_consume()
    {
        using Pr1HitFixture fx = NewHitFixture();
        MonsterEntity summon = fx.SpawnMonster(SummonId);
        fx.ResetRecorder();
        fx.Hits.ApplySkillHitRows(summon, NpcStrike, 1, fx.DamageRows());
        Assert.AreEqual(0, WeaponChargePresentation.TestMeleeSoulshotConsumeCount);
    }

    [Test]
    public void Magic_summon_with_spirit_uess_rows_no_weapon_impact_no_melee_consume()
    {
        using Pr1HitFixture fx = NewHitFixture();
        MonsterEntity summon = fx.SpawnMonster(SummonId);
        ArmBeastSoulshotAlias(summon, summon.transform.position + Vector3.up);
        EntityActionSkill.TryApplyWeaponCharge(summon, BeastChargeFromNet(2008));
        Hit[] rows = { new Hit(TargetA, 51, FlagSoulshot) };
        WeaponChargePresentation.TestMeleeSoulshotConsumeCount = 0;
        fx.ResetRecorder();
        fx.Hits.ApplySkillHitRows(summon, Hurricane, 1, rows);
        fx.AssertSpellRowsOnly(1);
        Assert.AreEqual(0, WeaponChargePresentation.TestMeleeSoulshotConsumeCount);
        Assert.IsTrue(summon.IsSpiritshotCharged, "spell rows do not consume spirit charge");
    }

    [Test]
    public void Magic_spirit_release_one_shot_sound_even_when_rows_aoe_three()
    {
        MonsterEntity summon = SummonAt(SummonId, new Vector3(8f, 0f, 4f));
        try
        {
            ArmBeastSoulshotAlias(summon, summon.transform.position + Vector3.up);
            EntityActionSkill.TryApplyWeaponCharge(summon, BeastChargeFromNet(2008));
            _shotPlays = 0;
            SkillCastSound.PlayReleaseForTests(SummonId, summon, "", "Throw", "aoe-spirit-test", Hurricane, 1);
            Assert.AreEqual(1, _shotPlays, "spirit consume plays one shot SFX per cast release, not per AoE row");
            Assert.AreEqual(WeaponChargeAudioPhase.MagicSpiritConsume, WeaponChargeSkillPlayback.TestLastImpactPhase);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(summon.gameObject);
        }
    }

    [Test]
    public void Magic_aoe_three_targets_one_spell_booking_no_melee_impact()
    {
        using Pr1HitFixture fx = NewHitFixture();
        fx.RegisterTarget(TargetB);
        fx.RegisterTarget(TargetC);
        MonsterEntity summon = fx.SpawnMonster(SummonId);
        Hit[] rows =
        {
            new Hit(TargetA, 10, 0),
            new Hit(TargetB, 11, 0),
            new Hit(TargetC, 12, 0),
        };
        fx.ResetRecorder();
        fx.Hits.ApplySkillHitRows(summon, Hurricane, 1, rows);
        Assert.AreEqual(0, fx.Rec.WeaponImpactCount());
        Assert.AreEqual(3, fx.Rec.Reactions.Count);
    }

    [Test]
    public void Spell_hit_applied_before_target_death_voice()
    {
        using Pr1HitFixture fx = NewHitFixture();
        MonsterEntity summon = fx.SpawnMonster(SummonId);
        fx.ResetRecorder();
        fx.Hits.ApplySkillHitRows(summon, Hurricane, 1, fx.DamageRows());
        Assert.AreEqual(1, fx.Rec.Reactions.Count, "hit reaction before death");
        CombatPipelineRuntime.OnDeath(fx.Target, alreadyCorpse: false);
        int damageVoices = 0;
        foreach (CombatSoundCue cue in fx.Rec.Cues)
        {
            if (cue.Kind == CombatCueKind.TargetDamageVoice)
                damageVoices++;
        }

        Assert.AreEqual(1, damageVoices);
    }

    [Test]
    public void Normal_attack_without_soulshot_no_consume()
    {
        using AttackSplashHarness fx = new AttackSplashHarness(AttackerId, TargetA);
        MonsterEntity mob = fx.SpawnMonster(AttackerId);
        var swing = AttackSwing(AttackerId, TargetA, damage: 12, flags: 0);
        WeaponChargePresentation.TestMeleeSoulshotConsumeCount = 0;
        fx.ApplyAttackState(swing);
        fx.FireAttackShot(mob);
        Assert.AreEqual(0, WeaponChargePresentation.TestMeleeSoulshotConsumeCount);
    }

    [Test]
    public void Normal_attack_with_soulshot_consume_once()
    {
        using AttackSplashHarness fx = new AttackSplashHarness(AttackerId, TargetA);
        MonsterEntity mob = fx.SpawnMonster(AttackerId);
        mob.IsSoulshotCharged = true;
        mob.ActiveWeaponChargeSkillId = 2033;
        mob.ActiveWeaponChargeShot = WeaponChargeShot.Soulshot;
        mob.ActiveWeaponChargeUser = ShotUser.Beast;
        var swing = AttackSwing(AttackerId, TargetA, damage: 15, flags: FlagSoulshot);
        WeaponChargePresentation.TestMeleeSoulshotConsumeCount = 0;
        fx.ApplyAttackState(swing);
        fx.FireAttackShot(mob);
        Assert.AreEqual(1, WeaponChargePresentation.TestMeleeSoulshotConsumeCount);
    }

    [Test]
    public void Charge_twice_with_melee_consume_between()
    {
        MonsterEntity summon = SummonAt(SummonId, Vector3.forward * 3f);
        try
        {
            ArmBeastSoulshotAlias(summon, summon.transform.position + Vector3.up);
            EntityActionSkill.TryApplyWeaponCharge(summon, BeastChargeFromNet(2033));
            WeaponChargePresentation.PlayMeleeSoulshotConsume(summon);
            EntityActionSkill.TryApplyWeaponCharge(summon, BeastChargeFromNet(2033));
            Assert.AreEqual(2, WeaponChargeSkillPlayback.TestActivationPlayCount);
            WeaponChargePresentation.PlayMeleeSoulshotConsume(summon);
            Assert.AreEqual(2, WeaponChargePresentation.TestMeleeSoulshotConsumeCount);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(summon.gameObject);
        }
    }

    [Test]
    public void Player_soulshot_activation_unchanged_cast_not_shot()
    {
        var go = new GameObject("player-charge");
        var player = go.AddComponent<PlayerEntity>();
        player.Identity = new EntityIdentity { Id = PlayerId };
        try
        {
            var dto = new MagicSkillUseDto();
            dto.InitFromNet(PlayerId, PlayerId, 2039, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0);
            _castPlays = 0;
            _shotPlays = 0;
            WeaponChargeSkillPlayback.TestActivationPlayCount = 0;
            LogAssert.Expect(LogType.Error, AttachFailure);
            EntityActionSkill.TryApplyWeaponCharge(player, dto);
            Assert.AreEqual(1, WeaponChargeSkillPlayback.TestActivationPlayCount);
            Assert.AreEqual(0, _shotPlays);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    static Pr1HitFixture NewHitFixture() => new Pr1HitFixture(SummonId, TargetA);

    static AttackStateMsg AttackSwing(int attacker, int target, int damage, byte flags) => new AttackStateMsg
    {
        AttackerValue = (uint)attacker,
        AttackerGeneration = 1,
        TargetValue = (uint)target,
        TargetGeneration = 1,
        Damage = damage,
        Flags = flags,
    };

    static MagicSkillUseDto BeastChargeFromNet(int skillId) =>
        MagicSkillUseDto.FromNet(new MagicSkillUseNetMsg
        {
            CasterObjectId = SummonId,
            TargetObjectId = SummonId,
            SkillId = skillId,
            SkillLevel = 1,
            HitTimeMs = 0,
            CastTimeMs = 0,
        });

    static MonsterEntity SummonAt(int objectId, Vector3 position = default)
    {
        var go = new GameObject("summon-" + objectId);
        go.transform.position = position;
        var summon = go.AddComponent<MonsterEntity>();
        summon.Identity = new EntityIdentity { Id = objectId, Owned = true };
        return summon;
    }

    static void ArmBeastSoulshotAlias(Entity entity, Vector3 aliasWorldPos)
    {
        Gear gear = entity.GetComponent<Gear>();
        if (gear == null)
            gear = entity.gameObject.AddComponent<Gear>();
        typeof(Entity).GetField("_gear", Inst)?.SetValue(entity, gear);
        var meshGo = new GameObject("LineageMonsters.pet_test");
        meshGo.transform.SetParent(entity.transform);
        var alias = new GameObject(WeaponChargeAttach.BeastSoulAliasPrimary);
        alias.transform.SetParent(meshGo.transform);
        alias.transform.position = aliasWorldPos;
    }

    internal sealed class PipelineRecorder : ICombatSoundSink, ICombatReactionSink
    {
        public readonly List<CombatSoundCue> Cues = new List<CombatSoundCue>();
        public readonly List<string> Reactions = new List<string>();
        public float Now;

        public bool Play(CombatSoundCue cue)
        {
            Cues.Add(cue);
            return true;
        }

        public void ShowHitReaction(object target, int targetId, bool crit, bool shielded) =>
            Reactions.Add(targetId + (crit ? ":crit" : "") + (shielded ? ":shield" : ""));

        public int WeaponImpactCount()
        {
            int n = 0;
            foreach (CombatSoundCue cue in Cues)
            {
                if (cue.Kind == CombatCueKind.Impact || cue.Kind == CombatCueKind.ImpactCrit ||
                    cue.Kind == CombatCueKind.ShieldBlock)
                    n++;
            }

            return n;
        }
    }

    sealed class Pr1HitFixture : IDisposable
    {
        public readonly Entity Target;
        public readonly HitManager Hits;
        public readonly PipelineRecorder Rec = new PipelineRecorder();

        readonly GameObject _worldGo;
        readonly World _world;
        readonly WorldEntityRegistry<Entity> _entities = new WorldEntityRegistry<Entity>();
        readonly List<GameObject> _spawned = new List<GameObject>();

        public Pr1HitFixture(int casterId, int targetId)
        {
            CombatPipelineRuntime.BindPipelineForEditModeTests(
                new CombatEventPipeline(Rec, Rec, () => Rec.Now));
            _worldGo = new GameObject("pr1-hit-world");
            _world = _worldGo.AddComponent<World>();
            typeof(World).GetField("_entities", Inst).SetValue(_world, _entities);
            Target = SpawnTarget(targetId);
            var hitsGo = new GameObject("hits");
            Hits = hitsGo.AddComponent<HitManager>();
            typeof(HitManager).GetField("_world", Inst).SetValue(Hits, _world);
            HitPacketServices.Bind(hits: Hits);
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
            _spawned.Add(go);
            return monster;
        }

        public void RegisterTarget(int objectId) => SpawnTarget(objectId);

        Entity SpawnTarget(int objectId)
        {
            var go = new GameObject("target-" + objectId);
            var entity = go.AddComponent<UserEntity>();
            entity.Identity = new EntityIdentity { Id = objectId };
            entity.Appearance = new Appearance { CollisionHeight = 24f };
            entity.Status = new Status();
            entity.Status.SetHp(100);
            _entities.TryRegisterUser(objectId, entity);
            _spawned.Add(go);
            return entity;
        }

        public Hit[] DamageRows() => new[] { new Hit(Target.Identity.Id, 42, 0) };

        public void ResetRecorder()
        {
            Rec.Cues.Clear();
            Rec.Reactions.Clear();
            Rec.Now = 0f;
            CombatPipelineRuntime.Pipeline.Clear();
        }

        public void AssertSpellRowsOnly(int rowCount)
        {
            Assert.AreEqual(0, Rec.WeaponImpactCount());
            Assert.AreEqual(rowCount, Rec.Reactions.Count);
        }

        public void Dispose()
        {
            HitPacketServices.Bind(hits: null);
            CombatPipelineRuntime.ClearPipelineForEditModeTests();
            if (Hits != null)
                UnityEngine.Object.DestroyImmediate(Hits.gameObject);
            if (_worldGo != null)
                UnityEngine.Object.DestroyImmediate(_worldGo);
            foreach (GameObject go in _spawned)
            {
                if (go != null)
                    UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }

    sealed class AttackSplashHarness : IDisposable
    {
        public readonly HitManager Hits;

        readonly GameObject _worldGo;
        readonly World _world;
        readonly WorldEntityRegistry<Entity> _entities = new WorldEntityRegistry<Entity>();
        readonly NetSession _session;
        readonly List<GameObject> _spawned = new List<GameObject>();

        public AttackSplashHarness(int attackerId, int targetId)
        {
            CombatPipelineRuntime.BindPipelineForEditModeTests(
                new CombatEventPipeline(new PipelineRecorder(), new PipelineRecorder(), () => 0f));
            _worldGo = new GameObject("pr1-attack-world");
            _world = _worldGo.AddComponent<World>();
            typeof(World).GetField("_entities", Inst).SetValue(_world, _entities);
            SpawnUser(targetId);
            var actions = new EntityActionMachine(null, null, null, null, null);
            var worldApply = new WorldPacketApply(null, null, null, null, new MonsterWorldApply(actions), null, null, null, null);
            WorldApplyPacketServices.Bind(gameWorld: _world, worldApply: worldApply);
            var hitsGo = new GameObject("hits");
            Hits = hitsGo.AddComponent<HitManager>();
            typeof(HitManager).GetField("_world", Inst).SetValue(Hits, _world);
            HitPacketServices.Bind(hits: Hits);
            var sessionGo = new GameObject("session");
            _session = sessionGo.AddComponent<NetSession>();
            typeof(NetSession).GetField("_combatAttack", Inst)
                .SetValue(_session, new CombatAttackApplyService());
            ZoneWireEntityRegistry.NoteWirePresence(attackerId, 1);
            ZoneWireEntityRegistry.NoteWirePresence(targetId, 1);
            ZoneWireEntityRegistry.NoteLocalInstanceBound(attackerId);
            ZoneWireEntityRegistry.NoteLocalInstanceBound(targetId);
        }

        public MonsterEntity SpawnMonster(int objectId)
        {
            var go = new GameObject("mob-" + objectId);
            var monster = go.AddComponent<MonsterEntity>();
            monster.Identity = new EntityIdentity { Id = objectId };
            monster.Appearance = new Appearance { CollisionHeight = 24f };
            monster.Status = new Status();
            monster.Status.SetHp(100);
            _entities.RegisterNpc(objectId, monster);
            ZoneWireEntityRegistry.NoteWirePresence(objectId, 1);
            ZoneWireEntityRegistry.NoteLocalInstanceBound(objectId);
            _spawned.Add(go);
            return monster;
        }

        void SpawnUser(int objectId)
        {
            var go = new GameObject("tgt-" + objectId);
            var entity = go.AddComponent<UserEntity>();
            entity.Identity = new EntityIdentity { Id = objectId };
            entity.Appearance = new Appearance { CollisionHeight = 24f };
            entity.Status = new Status();
            entity.Status.SetHp(100);
            _entities.TryRegisterUser(objectId, entity);
            _spawned.Add(go);
        }

        public void ApplyAttackState(AttackStateMsg msg)
        {
            DeferredTargetHp.ClearAll();
            _session.ApplyAttackState(msg);
        }

        public void FireAttackShot(Entity attacker) => Hits.PresentHitAtAttackShot(attacker);

        public void Dispose()
        {
            HitPacketServices.Bind(hits: null);
            WorldApplyPacketServices.Bind(gameWorld: null, worldApply: null);
            CombatPipelineRuntime.ClearPipelineForEditModeTests();
            ZoneWireEntityRegistry.Clear();
            if (Hits != null)
                UnityEngine.Object.DestroyImmediate(Hits.gameObject);
            if (_session != null)
                UnityEngine.Object.DestroyImmediate(_session.gameObject);
            if (_worldGo != null)
                UnityEngine.Object.DestroyImmediate(_worldGo);
            foreach (GameObject go in _spawned)
            {
                if (go != null)
                    UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}