using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>#3049 Part B — target soulshot fog must follow Attack row HITFLAG_USESS, not stale IsSoulshotCharged.</summary>
public sealed class AttackSoulshotTargetFog3049EditModeTests
{
    const int CasterId = 3_049_001;
    const int TargetId = 3_049_002;
    const byte FlagSoulshot = 0x10;
    const int SoulshotImpactEffectId = 99998;
    const int NormalImpactEffectId = 99997;

    static readonly BindingFlags Inst = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    SoulshotFogFixture _fx;
    AudioClip _stubClip;
    System.Func<string, AudioClip> _prevLoadClip;

    [SetUp]
    public void SetUp()
    {
        HitManager.EditModePlayerImpactEffectIds.Clear();
        _stubClip = AudioClip.Create("soulshot-fog-editmode-stub", 4410, 1, 44100, false);
        _prevLoadClip = InterludeSfxBridge.LoadClip;
        InterludeSfxBridge.LoadClip = _ => _stubClip;
        _fx = new SoulshotFogFixture(CasterId, TargetId);
    }

    [TearDown]
    public void TearDown()
    {
        InterludeSfxBridge.LoadClip = _prevLoadClip;
        if (_stubClip != null)
            UnityEngine.Object.DestroyImmediate(_stubClip);
        _fx?.Dispose();
        _fx = null;
        HitManager.EditModePlayerImpactEffectIds.Clear();
    }

    [Test]
    public void Target_soulshot_fog_follows_HITFLAG_USESS_not_stale_charge_flag()
    {
        _fx.Caster.IsSoulshotCharged = false;
        PresentHit(flags: FlagSoulshot);
        Assert.Contains(SoulshotImpactEffectId, HitManager.EditModePlayerImpactEffectIds);
    }

    [Test]
    public void Target_soulshot_fog_absent_when_USESS_clear_even_if_charge_flag_stale()
    {
        _fx.Caster.IsSoulshotCharged = true;
        PresentHit(flags: 0);
        Assert.Contains(NormalImpactEffectId, HitManager.EditModePlayerImpactEffectIds);
        Assert.IsFalse(HitManager.EditModePlayerImpactEffectIds.Contains(SoulshotImpactEffectId));
        Assert.IsTrue(_fx.Caster.IsSoulshotCharged, "miss row without USESS must not clear charge on attacker effects path");
    }

    void PresentHit(byte flags)
    {
        Hit[] rows = { new Hit(TargetId, 42, flags) };
        var packet = new AttackDto();
        packet.SetHitList(rows);
        MethodInfo method = typeof(HitManager).GetMethod("TryPresentMeleeHitFromAttackPacket", Inst);
        Assert.IsNotNull(method);
        bool ok = (bool)method.Invoke(_fx.Hits, new object[] { _fx.Caster, _fx.Target, packet, 0, true, true });
        Assert.IsTrue(ok);
    }

    sealed class SoulshotFogFixture : System.IDisposable
    {
        public readonly PlayerEntity Caster;
        public readonly MonsterEntity Target;
        public readonly HitManager Hits;
        public readonly CombatPipelineRecorder Rec = new CombatPipelineRecorder();

        readonly GameObject _worldGo;
        readonly World _world;
        readonly WorldEntityRegistry<Entity> _entities = new WorldEntityRegistry<Entity>();
        readonly GameObject _effectsGo;
        readonly EffectManager _effects;

        public SoulshotFogFixture(int casterId, int targetId)
        {
            CombatPipelineRuntime.BindPipelineForEditModeTests(
                new CombatEventPipeline(Rec, Rec, () => Rec.Now));

            _worldGo = new GameObject("soulshot-fog-world");
            _world = _worldGo.AddComponent<World>();
            typeof(World).GetField("_entities", Inst)?.SetValue(_world, _entities);

            var casterGo = new GameObject("caster");
            Caster = casterGo.AddComponent<PlayerEntity>();
            Caster.Identity = new EntityIdentity { Id = casterId };
            WirePlayerMeleeSoulshotGear(casterGo, Caster);
            _entities.RegisterPlayer(casterId, Caster);

            var targetGo = new GameObject("target");
            Target = targetGo.AddComponent<MonsterEntity>();
            Target.Identity = new EntityIdentity { Id = targetId, NpcId = 20_001 };
            var npcgrp = new Npcgrp
            {
                NpcId = 20_001,
                DefenseSounds = new[] { "MonSound.Hit_normal_3" },
            };
            Target.NpcData = new NpcData(new NpcName(), npcgrp);
            Target.Appearance = new Appearance { CollisionHeight = 24f };
            Target.Status = new Status();
            Target.Status.SetHp(100);
            _entities.TryRegisterUser(targetId, Target);

            _effectsGo = new GameObject("soulshot-fog-fx");
            _effectsGo.SetActive(false);
            _effects = _effectsGo.AddComponent<EffectManager>();
            EffectDatabase database = AssetDatabase.LoadAssetAtPath<EffectDatabase>(EffectDatabase.GlobalEffectDatabasePath);
            Assert.NotNull(database, EffectDatabase.GlobalEffectDatabasePath);
            _effects.database = database;
            _effectsGo.SetActive(true);
            GlobalEffectsPacketServices.Bind(effects: _effects);

            var hitsGo = new GameObject("hits");
            Hits = hitsGo.AddComponent<HitManager>();
            typeof(HitManager).GetField("_world", Inst)?.SetValue(Hits, _world);
            HitPacketServices.Bind(hits: Hits);
        }

        public void Dispose()
        {
            HitPacketServices.Bind(hits: null);
            CombatPipelineRuntime.ClearPipelineForEditModeTests();
            GlobalEffectsPacketServices.Bind(effects: null);
            if (_effectsGo != null)
                UnityEngine.Object.DestroyImmediate(_effectsGo);
            if (_worldGo != null)
                UnityEngine.Object.DestroyImmediate(_worldGo);
        }

        static void WirePlayerMeleeSoulshotGear(GameObject casterGo, PlayerEntity caster)
        {
            Gear gear = casterGo.AddComponent<Gear>();
            typeof(Entity).GetField("_gear", Inst)?.SetValue(caster, gear);
            var hand = new GameObject("Sword Bone");
            hand.transform.SetParent(casterGo.transform);
            var weaponMesh = new GameObject(Gear.weaponName + "0");
            weaponMesh.transform.SetParent(hand.transform);
            var weapongrp = new Weapongrp { Grade = ItemGrade.none };
            var weapon = new Weapon(1, new ItemName(), weapongrp);
            typeof(Gear).GetField("_rightHandWeapon", Inst)?.SetValue(gear, weapon);
        }

        internal sealed class CombatPipelineRecorder : ICombatSoundSink, ICombatReactionSink
        {
            public float Now;

            public bool Play(CombatSoundCue cue) => true;

            public void ShowHitReaction(object target, int targetId, bool crit, bool shielded) { }
        }
    }
}