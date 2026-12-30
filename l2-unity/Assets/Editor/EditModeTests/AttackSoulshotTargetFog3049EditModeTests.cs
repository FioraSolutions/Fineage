using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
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

    [SetUp]
    public void SetUp()
    {
        HitManager.EditModePlayerImpactEffectIds.Clear();
        _fx = new SoulshotFogFixture(CasterId, TargetId);
    }

    [TearDown]
    public void TearDown()
    {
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
        public readonly UserEntity Target;
        public readonly HitManager Hits;

        readonly GameObject _worldGo;
        readonly World _world;
        readonly WorldEntityRegistry<Entity> _entities = new WorldEntityRegistry<Entity>();
        readonly GameObject _effectsGo;
        readonly EffectManager _effects;

        public SoulshotFogFixture(int casterId, int targetId)
        {
            _worldGo = new GameObject("soulshot-fog-world");
            _world = _worldGo.AddComponent<World>();
            typeof(World).GetField("_entities", Inst)?.SetValue(_world, _entities);

            var casterGo = new GameObject("caster");
            Caster = casterGo.AddComponent<PlayerEntity>();
            Caster.Identity = new EntityIdentity { Id = casterId };
            _entities.RegisterPlayer(casterId, Caster);

            var targetGo = new GameObject("target");
            Target = targetGo.AddComponent<UserEntity>();
            Target.Identity = new EntityIdentity { Id = targetId };
            Target.Appearance = new Appearance { CollisionHeight = 24f };
            Target.Status = new Status();
            Target.Status.SetHp(100);
            _entities.TryRegisterUser(targetId, Target);

            _effectsGo = new GameObject("effects");
            _effects = _effectsGo.AddComponent<EffectManager>();
            GlobalEffectsPacketServices.Bind(effects: _effects);

            var hitsGo = new GameObject("hits");
            Hits = hitsGo.AddComponent<HitManager>();
            typeof(HitManager).GetField("_world", Inst)?.SetValue(Hits, _world);
            HitPacketServices.Bind(hits: Hits);
        }

        public void Dispose()
        {
            GlobalEffectsPacketServices.Bind(effects: null);
            if (_effectsGo != null)
                Object.DestroyImmediate(_effectsGo);
            if (_worldGo != null)
                Object.DestroyImmediate(_worldGo);
        }
    }
}