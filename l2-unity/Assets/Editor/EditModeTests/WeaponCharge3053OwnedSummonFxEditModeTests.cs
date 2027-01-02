using System.Collections.Generic;
using System.Reflection;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;

/// <summary>#3053 regression: owned summon beast shot activation must not be dropped by crowd FX gates (#2975 / #3441).</summary>
public sealed class WeaponCharge3053OwnedSummonFxEditModeTests
{
    const int LocalHeroId = 630_001;
    const int OwnedSummonId = 630_031;
    const int RemoteSummonId = 630_099;
    const int BeastSoulSkillId = 2033;

    static readonly BindingFlags Inst = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    readonly Dictionary<int, CrowdDetailTier> _tiers = new Dictionary<int, CrowdDetailTier>();
    PlayerEntity _prevLocal;
    World _prevWorld;
    GameObject _heroGo;
    GameObject _worldGo;
    WorldEntityRegistry<Entity> _entities;

    [SetUp]
    public void SetUp()
    {
        SkillFxSpawnGate.ResetCountersForEditModeTests();
        ReleaseAllBudgetSlots();
        _tiers.Clear();
        VisibilityTierRegistry.Bind(id => _tiers.TryGetValue(id, out CrowdDetailTier t) ? t : CrowdDetailTier.T1Near, _ => true);

        _prevLocal = DomainPacketServices.LocalPlayer;
        _prevWorld = ControllerPacketServices.GameWorld;

        _heroGo = new GameObject("hero-3053-fx");
        var hero = _heroGo.AddComponent<PlayerEntity>();
        hero.Identity = new EntityIdentity { Id = LocalHeroId };
        DomainPacketServices.Bind(localPlayer: hero);

        _entities = new WorldEntityRegistry<Entity>();
        _worldGo = new GameObject("world-3053-fx");
        var world = _worldGo.AddComponent<World>();
        typeof(World).GetField("_entities", Inst)?.SetValue(world, _entities);
        ControllerPacketServices.Bind(gameWorld: world);
    }

    [TearDown]
    public void TearDown()
    {
        VisibilityTierRegistry.Clear();
        ControllerPacketServices.Bind(gameWorld: _prevWorld, effects: null);
        DomainPacketServices.Bind(localPlayer: _prevLocal);
        if (_heroGo != null)
            Object.DestroyImmediate(_heroGo);
        if (_worldGo != null)
            Object.DestroyImmediate(_worldGo);
        ReleaseAllBudgetSlots();
    }

    static void ReleaseAllBudgetSlots()
    {
        while (FxBudgetRegistry.ActiveT2 > 0)
            FxBudgetRegistry.Release(CrowdDetailTier.T2Mid);
        while (FxBudgetRegistry.ActiveT3 > 0)
            FxBudgetRegistry.Release(CrowdDetailTier.T3Far);
    }

    MonsterEntity RegisterSummon(int objectId, bool owned)
    {
        var go = new GameObject("summon-" + objectId);
        var summon = go.AddComponent<MonsterEntity>();
        summon.Identity = new EntityIdentity { Id = objectId, Owned = owned };
        _entities.RegisterNpc(objectId, summon);
        return summon;
    }

    static void ArmSoulshotAlias(Entity entity)
    {
        Gear gear = entity.GetComponent<Gear>() ?? entity.gameObject.AddComponent<Gear>();
        typeof(Entity).GetField("_gear", Inst)?.SetValue(entity, gear);
        var meshGo = new GameObject("LineageMonsters.pet_test");
        meshGo.transform.SetParent(entity.transform);
        var alias = new GameObject(WeaponChargeAttach.BeastSoulAliasPrimary);
        alias.transform.SetParent(meshGo.transform);
        alias.transform.position = entity.transform.position + Vector3.up;
    }

    [Test]
    public void Locally_owned_summon_is_high_priority_caster()
    {
        RegisterSummon(OwnedSummonId, owned: true);
        _tiers[OwnedSummonId] = CrowdDetailTier.TCulled;
        Assert.IsTrue(FxBudgetPriority.IsLocallyOwnedPawn(OwnedSummonId));
        Assert.IsTrue(FxBudgetPriority.IsHighPriorityCaster(OwnedSummonId, 0));
    }

    [Test]
    public void Owned_summon_passes_spawn_gate_and_ephemeral_visibility_when_draw_culled()
    {
        MonsterEntity owned = RegisterSummon(OwnedSummonId, owned: true);
        _tiers[OwnedSummonId] = CrowdDetailTier.TCulled;

        Assert.IsTrue(SkillFxSpawnGate.TryAllowSpawn(OwnedSummonId, 0, out SkillFxSpawnSkipReason reason));
        Assert.AreEqual(SkillFxSpawnSkipReason.None, reason);
        Assert.IsTrue(WorldShortEffectVisibility.ShouldShowOnCaster(OwnedSummonId));
        Assert.IsTrue(
            WorldShortEffectVisibility.ShouldShowEphemeralPlayEffect(BeastSoulSkillId, owned.transform));

        RegisterSummon(RemoteSummonId, owned: false);
        _tiers[RemoteSummonId] = CrowdDetailTier.TCulled;
        Assert.IsFalse(SkillFxSpawnGate.TryAllowSpawn(RemoteSummonId, 0, out reason));
        Assert.AreEqual(SkillFxSpawnSkipReason.DrawVisibility, reason);
    }

    [Test]
    public void Owned_summon_charge_activation_playback_requests_vfx_when_effect_manager_bound()
    {
        var effectsGo = new GameObject("effects-3053");
        var effects = effectsGo.AddComponent<EffectManager>();
        ControllerPacketServices.Bind(effects: effects);

        MonsterEntity owned = RegisterSummon(OwnedSummonId, owned: true);
        _tiers[OwnedSummonId] = CrowdDetailTier.T3Far;
        ArmSoulshotAlias(owned);

        MagicSkillUseDto dto = MagicSkillUseDto.FromNet(new MagicSkillUseNetMsg
        {
            CasterObjectId = OwnedSummonId,
            TargetObjectId = OwnedSummonId,
            SkillId = BeastSoulSkillId,
            SkillLevel = 1,
        });

        WeaponChargeSkillPlayback.TestActivationPlayCount = 0;
        int effectId = WeaponChargeSkillPlayback.Play(effects, owned, dto);

        Assert.AreEqual(BeastSoulSkillId, effectId);
        Assert.AreEqual(1, WeaponChargeSkillPlayback.TestActivationPlayCount);

        try
        {
            Object.DestroyImmediate(effectsGo);
        }
        catch
        {
            // EffectManager may retain pooled children; activation path must have run without gate early-out.
        }
    }
}