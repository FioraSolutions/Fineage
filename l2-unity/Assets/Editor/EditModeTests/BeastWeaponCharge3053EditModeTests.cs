using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using System.Text.RegularExpressions;

/// <summary>#3053 — beast soulshot / spiritshot MagicSkillUse: charge catalog, packet decode, SFX/VFX routing, lifecycle.</summary>
public sealed class BeastWeaponCharge3053EditModeTests
{
    const int SummonId = 500_031;
    const int RemoteSummonId = 500_099;
    const int LocalHeroId = 500_001;
    static readonly int[] ExpectedChargeSkillIds =
    {
        2008, 2009, 2033,
        2039, 2047, 2061,
        2150, 2151, 2152, 2153, 2154,
        2155, 2156, 2157, 2158, 2159,
        2160, 2161, 2162, 2163, 2164,
    };

    static readonly AudioClip StubClip = AudioClip.Create("beast-weapon-charge-stub", 4410, 1, 44100, false);

    Func<string, AudioClip> _prevLoadClip;
    Action<int, Vector3, bool, AudioClip, float> _prevPlayCastForCaster;
    World _prevWorldApply;
    PlayerEntity _prevLocalHero;
    WorldEntityRegistry<Entity> _entities;
    GameObject _worldGo;
    GameObject _heroGo;
    PlayerEntity _localHero;
    World _world;
    int _lastWeaponChargeCastCasterId;
    Vector3 _lastWeaponChargeCastPos;
    bool _sawWeaponChargeCast;

    [OneTimeSetUp]
    public void BindSkillgrp() => EditModeSkillgrp.Bind();

    [SetUp]
    public void BindEditModeAudioBridgeAndWorld()
    {
        // EditMode does not boot AudioPacketServices; InterludeSfx.Load returns null without this bridge.
        _prevLoadClip = InterludeSfxBridge.LoadClip;
        _prevPlayCastForCaster = InterludeSfxBridge.PlayCastForCaster;
        _lastWeaponChargeCastCasterId = 0;
        _lastWeaponChargeCastPos = default;
        _sawWeaponChargeCast = false;
        InterludeSfxBridge.LoadClip = _ => StubClip;
        InterludeSfxBridge.PlayCastForCaster = (casterId, pos, isHero, clip, vol) =>
        {
            _sawWeaponChargeCast = true;
            _lastWeaponChargeCastCasterId = casterId;
            _lastWeaponChargeCastPos = pos;
        };

        _entities = new WorldEntityRegistry<Entity>();
        _worldGo = new GameObject("beast-charge-editmode-world");
        _world = _worldGo.AddComponent<World>();
        InjectWorldEntities(_world, _entities);
        _prevWorldApply = WorldApplyPacketServices.GameWorld;
        WorldApplyPacketServices.Bind(gameWorld: _world);

        _prevLocalHero = DomainPacketServices.LocalPlayer;
        _heroGo = new GameObject("beast-charge-local-hero");
        _localHero = _heroGo.AddComponent<PlayerEntity>();
        _localHero.Identity = new EntityIdentity { Id = LocalHeroId };
        _localHero.transform.position = Vector3.zero;
        _entities.RegisterPlayer(LocalHeroId, _localHero);
        DomainPacketServices.Bind(localPlayer: _localHero);
    }

    [TearDown]
    public void RestoreEditModeAudioBridgeAndWorld()
    {
        InterludeSfxBridge.LoadClip = _prevLoadClip;
        InterludeSfxBridge.PlayCastForCaster = _prevPlayCastForCaster;
        DomainPacketServices.Bind(localPlayer: _prevLocalHero);
        WorldApplyPacketServices.Bind(gameWorld: _prevWorldApply);
        if (_heroGo != null)
            UnityEngine.Object.DestroyImmediate(_heroGo);
        if (_worldGo != null)
            UnityEngine.Object.DestroyImmediate(_worldGo);
        _heroGo = null;
        _localHero = null;
        _worldGo = null;
        _world = null;
        _entities = null;
    }

    static void InjectWorldEntities(World world, WorldEntityRegistry<Entity> entities)
    {
        FieldInfo field = typeof(World).GetField("_entities", BindingFlags.Instance | BindingFlags.NonPublic);
        field?.SetValue(world, entities);
    }

    static void ArmBeastSoulshotAlias(Entity entity, Vector3 aliasWorldPos)
    {
        Gear gear = entity.GetComponent<Gear>();
        if (gear == null)
            gear = entity.gameObject.AddComponent<Gear>();
        typeof(Entity).GetField("_gear", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(entity, gear);
        var meshGo = new GameObject("LineageMonsters.pet_test");
        meshGo.transform.SetParent(entity.transform);
        var alias = new GameObject(WeaponChargeAttach.BeastSoulAliasPrimary);
        alias.transform.SetParent(meshGo.transform);
        alias.transform.position = aliasWorldPos;
    }

    static MagicSkillUseDto BeastChargeFromNet(int skillId, int objectId)
    {
        var wire = new MagicSkillUseNetMsg
        {
            CasterObjectId = objectId,
            TargetObjectId = objectId,
            SkillId = skillId,
            SkillLevel = 1,
            HitTimeMs = 0,
            CastTimeMs = 0,
            ReuseDelayMs = 0,
        };
        return MagicSkillUseDto.FromNet(wire);
    }

    MonsterEntity SummonAt(int objectId, Vector3 pos, bool owned = false)
    {
        var go = new GameObject("summon-" + objectId);
        go.transform.position = pos;
        var summon = go.AddComponent<MonsterEntity>();
        summon.Identity = new EntityIdentity { Id = objectId, Owned = owned };
        _entities.RegisterNpc(objectId, summon);
        return summon;
    }

    [TestCase(2033, WeaponChargeShot.Soulshot)]
    [TestCase(2008, WeaponChargeShot.Spiritshot)]
    [TestCase(2009, WeaponChargeShot.BlessedSpiritshot)]
    public void Beast_charge_packet_decodes_as_charge_without_cast_bar(int skillId, WeaponChargeShot shot)
    {
        MagicSkillUseDto dto = BeastChargeFromNet(skillId, SummonId);
        Assert.AreEqual(MagicSkillUseKind.Charge, dto.Kind);
        Assert.AreEqual(shot, dto.ChargeShot);
        Assert.AreEqual(ShotUser.Beast, dto.ChargeUser);
        Assert.IsFalse(MagicSkillPresentation.OpensCast(dto));
    }

    [TestCase(2033)]
    [TestCase(2008)]
    [TestCase(2009)]
    public void Beast_charge_OnMagicSkillUse_does_not_schedule_cast_shot_audio(int skillId)
    {
        MonsterEntity summon = SummonAt(SummonId, new Vector3(12f, 0f, 8f));
        try
        {
            MagicSkillUseDto dto = BeastChargeFromNet(skillId, SummonId);
            int genBefore = SkillCastSound.ScheduleGenerationForTests(SummonId);
            Assert.DoesNotThrow(() => SkillCastSound.OnMagicSkillUse(summon, dto));
            Assert.AreEqual(genBefore, SkillCastSound.ScheduleGenerationForTests(SummonId));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(summon.gameObject);
        }
    }

    [TestCase(2033, WeaponChargeShot.Soulshot)]
    [TestCase(2008, WeaponChargeShot.Spiritshot)]
    [TestCase(2009, WeaponChargeShot.BlessedSpiritshot)]
    public void Beast_charge_apply_sets_flags_and_beast_effect_id(int skillId, WeaponChargeShot shot)
    {
        MonsterEntity summon = SummonAt(SummonId, new Vector3(5f, 0f, 3f));
        try
        {
            ArmBeastSoulshotAlias(summon, summon.transform.position + Vector3.up);
            MagicSkillUseDto dto = BeastChargeFromNet(skillId, SummonId);
            Assert.IsTrue(EntityActionSkill.TryApplyWeaponCharge(summon, dto));
            bool soul = shot == WeaponChargeShot.Soulshot;
            Assert.AreEqual(soul, summon.IsSoulshotCharged);
            Assert.AreEqual(!soul, summon.IsSpiritshotCharged);
            int effectId = WeaponChargeSkill.EffectId(ShotUser.Beast, shot, skillId);
            Assert.AreEqual(skillId, effectId);
            Assert.AreEqual(skillId, summon.ActiveWeaponChargeSkillId);
            Assert.AreEqual(shot, summon.ActiveWeaponChargeShot);
            Assert.AreEqual(ShotUser.Beast, summon.ActiveWeaponChargeUser);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(summon.gameObject);
        }
    }

    [Test]
    public void Beast_spiritshot_then_magic_release_clears_spirit_charge()
    {
        MonsterEntity summon = SummonAt(SummonId, Vector3.one);
        try
        {
            ArmBeastSoulshotAlias(summon, summon.transform.position + Vector3.up);
            MagicSkillUseDto spirit = BeastChargeFromNet(2008, SummonId);
            EntityActionSkill.TryApplyWeaponCharge(summon, spirit);
            Assert.IsTrue(summon.IsSpiritshotCharged);
            const int magicSkillId = 1177;
            var castDto = new MagicSkillUseDto();
            castDto.InitFromNet(SummonId, SummonId, magicSkillId, 1, 1500, 1500, 0, 0, 0, 0, 0, 0, 0);
            LogAssert.Expect(LogType.Error, new Regex("\\[SkillCastSound\\] missing clip .* skill=" + magicSkillId + " phase=cast"));
            LogAssert.Expect(LogType.Error, new Regex("\\[SkillCastSound\\] voice missing skillId=" + magicSkillId));
            SkillCastSound.OnMagicSkillUse(summon, castDto);
            SkillCastEndLedger.BindPipelineCast(SummonId, 1UL, magicSkillId);
            LogAssert.Expect(LogType.Error, new Regex("\\[SkillCastSound\\] missing clip .* skill=" + magicSkillId + " phase=shot"));
            SkillCastSound.PlayReleaseForTests(SummonId, summon, "", "Throw", "magic-hit-test");
            Assert.IsFalse(summon.IsSpiritshotCharged);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(summon.gameObject);
        }
    }

    [Test]
    public void Beast_spiritshot_magic_release_spawns_charge_consume_effect()
    {
        MonsterEntity summon = SummonAt(SummonId, new Vector3(3f, 0f, 2f));
        try
        {
            ArmBeastSoulshotAlias(summon, summon.transform.position + Vector3.up);
            EntityActionSkill.TryApplyWeaponCharge(summon, BeastChargeFromNet(2008, SummonId));
            const int magicSkillId = 1177;
            WeaponChargePresentation.TestSpiritMagicConsumeEffectId = 0;
            WeaponChargePresentation.PlaySpiritshotConsumeOnMagicRelease(summon, magicSkillId, 1);
            Assert.AreEqual(2008, WeaponChargePresentation.TestSpiritMagicConsumeEffectId);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(summon.gameObject);
        }
    }

    [Test]
    public void Beast_spirit_charge_melee_consume_uses_soul_impact_skill_not_spirit_row()
    {
        MonsterEntity summon = SummonAt(SummonId, Vector3.one * 3f);
        try
        {
            ArmBeastSoulshotAlias(summon, summon.transform.position + Vector3.up);
            EntityActionSkill.TryApplyWeaponCharge(summon, BeastChargeFromNet(2008, SummonId));
            Assert.AreEqual(WeaponChargeShot.Spiritshot, summon.ActiveWeaponChargeShot);
            WeaponChargeSkillPlayback.TestLastImpactSkillId = 0;
            WeaponChargePresentation.PlayMeleeSoulshotConsume(summon);
            Assert.AreEqual(2033, WeaponChargeSkillPlayback.TestLastImpactSkillId);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(summon.gameObject);
        }
    }

    [Test]
    public void Beast_soulshot_melee_consume_uses_impact_path_not_activation()
    {
        WeaponChargePresentation.TestMeleeSoulshotConsumeCount = 0;
        MonsterEntity summon = SummonAt(SummonId, Vector3.one * 2f);
        try
        {
            ArmBeastSoulshotAlias(summon, summon.transform.position + Vector3.up);
            MagicSkillUseDto soul = BeastChargeFromNet(2033, SummonId);
            EntityActionSkill.TryApplyWeaponCharge(summon, soul);
            Assert.DoesNotThrow(() => WeaponChargePresentation.PlayMeleeSoulshotConsume(summon));
            Assert.AreEqual(1, WeaponChargePresentation.TestMeleeSoulshotConsumeCount);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(summon.gameObject);
        }
    }

    [Test]
    public void Remote_summon_charge_activation_uses_summon_object_id()
    {
        // Non-owned world cast SFX is hear-gated (AudioWorldGate, 28m). Place charger in range of local hero.
        Vector3 pos = new Vector3(12f, 0f, 8f);
        MonsterEntity remote = SummonAt(RemoteSummonId, pos, owned: false);
        try
        {
            ArmBeastSoulshotAlias(remote, remote.transform.position + Vector3.up);
            Assert.AreNotEqual(_localHero, remote);
            MagicSkillUseDto dto = BeastChargeFromNet(2008, RemoteSummonId);
            EntityActionSkill.TryApplyWeaponCharge(remote, dto);
            SkillCastSound.PlayWeaponChargeActivation(
                remote,
                ShotUser.Beast,
                WeaponChargeShot.Spiritshot,
                2008,
                1,
                pos);
            Assert.IsTrue(_sawWeaponChargeCast, "weapon-charge activation should play cast SFX at the charger");
            Assert.AreEqual(RemoteSummonId, _lastWeaponChargeCastCasterId);
            Assert.AreNotEqual(LocalHeroId, _lastWeaponChargeCastCasterId);
            Assert.AreEqual(pos, _lastWeaponChargeCastPos);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(remote.gameObject);
        }
    }

    [Test]
    public void Unsummon_clear_charges_leaves_no_stale_flags_on_reuse()
    {
        MonsterEntity summon = SummonAt(SummonId, Vector3.zero);
        try
        {
            ArmBeastSoulshotAlias(summon, summon.transform.position + Vector3.up);
            EntityActionSkill.TryApplyWeaponCharge(summon, BeastChargeFromNet(2033, SummonId));
            Assert.IsTrue(summon.IsSoulshotCharged);
            EntityWeaponChargeState.ClearCharges(summon);
            Assert.IsFalse(summon.IsSoulshotCharged);
            Assert.IsFalse(summon.IsSpiritshotCharged);
            Assert.AreEqual(0, summon.ActiveWeaponChargeSkillId);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(summon.gameObject);
        }
    }

    [Test]
    public void Shipped_charge_catalog_lists_exactly_21_expected_skill_ids()
    {
        string path = Path.Combine(Application.streamingAssetsPath, MagicSkillUseKindCatalog.RelativePath);
        string json = File.ReadAllText(path);
        MagicSkillUseKindCatalog.Table table = MagicSkillUseKindCatalog.Parse(json, path);
        Assert.AreEqual(21, table.ChargeCount);
        var ids = new HashSet<int>();
        foreach (int id in ExpectedChargeSkillIds)
        {
            Assert.IsTrue(MagicSkillUseKindCatalog.TryGetCharge(id, out _, out _, out _), "missing charge skillId=" + id);
            Assert.IsTrue(ids.Add(id), "duplicate expected id " + id);
        }
        Assert.AreEqual(21, ids.Count);
    }

    [Test]
    public void Player_weapon_charge_effect_ids_unchanged_except_blessed_spiritshot_uses_2061()
    {
        var playerShots = new (WeaponChargeShot shot, int[] skillIds, int[] effectIds)[]
        {
            (WeaponChargeShot.Soulshot, new[] { 2039, 2150, 2151, 2152, 2153, 2154 },
                new[] { 2039, 2039, 2039, 2039, 2039, 2039 }),
            (WeaponChargeShot.Spiritshot, new[] { 2047, 2155, 2156, 2157, 2158, 2159 },
                new[] { 2047, 2047, 2047, 2047, 2047, 2047 }),
            (WeaponChargeShot.BlessedSpiritshot, new[] { 2061, 2160, 2161, 2162, 2163, 2164 },
                new[] { 2061, 2061, 2061, 2061, 2061, 2061 }),
        };
        foreach ((WeaponChargeShot shot, int[] skillIds, int[] effectIds) row in playerShots)
        {
            for (int i = 0; i < row.skillIds.Length; i++)
            {
                int effect = WeaponChargeSkill.EffectId(ShotUser.Player, row.shot, row.skillIds[i]);
                Assert.AreEqual(row.effectIds[i], effect, "skillId=" + row.skillIds[i] + " shot=" + row.shot);
            }
        }
    }
}