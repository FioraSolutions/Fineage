using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>#2975 PR1+2: unified skill FX spawn gate, budget pairing, tag stamp before play.</summary>
public sealed class Issue2975SkillFxSpawnGateEditModeTests
{
    const int LocalId = 2975001;
    const int RemoteCaster = 2975002;
    const int RemoteTarget = 2975003;
    const int AttackerId = 2975004;

    readonly Dictionary<int, CrowdDetailTier> _tiers = new Dictionary<int, CrowdDetailTier>();
    CrowdDetailTier GetTier(int id) =>
        _tiers.TryGetValue(id, out CrowdDetailTier tier) ? tier : CrowdDetailTier.T1Near;

    static readonly BindingFlags Inst = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    PlayerEntity _prevLocal;
    World _prevWorld;
    GameObject _listenerGo;
    GameObject _worldGo;
    WorldEntityRegistry<Entity> _entities;

    [SetUp]
    public void SetUp()
    {
        SkillFxSpawnGate.ResetCountersForEditModeTests();
        ReleaseAllBudgetSlots();
        _tiers.Clear();
        VisibilityTierRegistry.Bind(GetTier, _ => true);
        _prevLocal = DomainPacketServices.LocalPlayer;
        _prevWorld = ControllerPacketServices.GameWorld;

        _listenerGo = new GameObject("listener-2975");
        var local = _listenerGo.AddComponent<PlayerEntity>();
        local.Identity = new EntityIdentity { Id = LocalId };
        DomainPacketServices.Bind(localPlayer: local);

        _entities = new WorldEntityRegistry<Entity>();
        _worldGo = new GameObject("world-2975");
        var world = _worldGo.AddComponent<World>();
        typeof(World).GetField("_entities", Inst)?.SetValue(world, _entities);
        ControllerPacketServices.Bind(gameWorld: world);
    }

    [TearDown]
    public void TearDown()
    {
        VisibilityTierRegistry.Clear();
        ControllerPacketServices.Bind(gameWorld: _prevWorld);
        DomainPacketServices.Bind(localPlayer: _prevLocal);
        if (_listenerGo != null)
            Object.DestroyImmediate(_listenerGo);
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

    [Test]
    public void Non_priority_culled_caster_skips_with_draw_visibility_reason_and_counter()
    {
        _tiers[RemoteCaster] = CrowdDetailTier.TCulled;
        Assert.IsFalse(SkillFxSpawnGate.TryAllowSpawn(RemoteCaster, 0, out SkillFxSpawnSkipReason reason));
        Assert.AreEqual(SkillFxSpawnSkipReason.DrawVisibility, reason);
        Assert.AreEqual(1, SkillFxSpawnGate.DrawVisibilitySkipCount);
    }

    [Test]
    public void High_priority_local_caster_bypasses_draw_cull_and_budget()
    {
        _tiers[LocalId] = CrowdDetailTier.TCulled;
        ReleaseAllBudgetSlots();

        Assert.IsTrue(SkillFxSpawnGate.TryAllowSpawn(LocalId, 0, out SkillFxSpawnSkipReason reason));
        Assert.AreEqual(SkillFxSpawnSkipReason.None, reason);
        Assert.AreEqual(0, FxBudgetRegistry.ActiveT3);
    }

    [Test]
    public void High_priority_caster_attacking_local_player_bypasses_throttle()
    {
        var attackerGo = new GameObject("attacker");
        var attacker = attackerGo.AddComponent<NpcEntity>();
        attacker.Identity = new EntityIdentity { Id = AttackerId };
        attacker.TargetId = LocalId;
        _entities.RegisterNpc(AttackerId, attacker);

        _tiers[AttackerId] = CrowdDetailTier.TCulled;
        Assert.IsTrue(FxBudgetPriority.IsHighPriorityCaster(AttackerId, RemoteTarget));
        Assert.IsTrue(SkillFxSpawnGate.TryAllowSpawn(AttackerId, RemoteTarget, out SkillFxSpawnSkipReason reason));
        Assert.AreEqual(SkillFxSpawnSkipReason.None, reason);

        Object.DestroyImmediate(attackerGo);
    }

    [Test]
    public void T3_budget_exhaustion_skips_with_budget_reason()
    {
        _tiers[RemoteCaster] = CrowdDetailTier.T3Far;
        CrowdLodProfile profile = CrowdLodProfileCatalog.LoadActive();
        int cap = profile.maxConcurrentSkillFxT3;
        for (int i = 0; i < cap; i++)
            Assert.IsTrue(FxBudgetRegistry.TryAcquire(CrowdDetailTier.T3Far, profile));

        Assert.IsFalse(SkillFxSpawnGate.TryAllowSpawn(RemoteCaster, 0, out SkillFxSpawnSkipReason reason));
        Assert.AreEqual(SkillFxSpawnSkipReason.BudgetTier3, reason);
        Assert.AreEqual(1, SkillFxSpawnGate.BudgetT3SkipCount);

        ReleaseAllBudgetSlots();
    }

    [Test]
    public void FxBudget_slot_released_when_gated_fx_destroyed()
    {
        _tiers[RemoteCaster] = CrowdDetailTier.T3Far;
        var profile = ScriptableObject.CreateInstance<CrowdLodProfile>();
        profile.maxConcurrentSkillFxT3 = 1;
        try
        {
            var fxGo = new GameObject("fx-budget-release");
            Assert.IsTrue(FxBudgetEffectRelease.TryTrackSpawn(fxGo, RemoteCaster, highPriority: false));
            Assert.AreEqual(1, FxBudgetRegistry.ActiveT3);
            Object.DestroyImmediate(fxGo);

            Assert.AreEqual(0, FxBudgetRegistry.ActiveT3);
        }
        finally
        {
            ReleaseAllBudgetSlots();
            Object.DestroyImmediate(profile);
        }
    }

    [UnityTest]
    public IEnumerator PlayResolvedVisual_on_T3_caster_releases_budget_when_fx_destroyed()
    {
        _tiers[RemoteCaster] = CrowdDetailTier.T3Far;

        var casterGo = new GameObject("t3-caster");
        var caster = casterGo.AddComponent<NpcEntity>();
        caster.Identity = new EntityIdentity { Id = RemoteCaster };

        var stubGo = new GameObject("stub-fx");
        var instance = stubGo.AddComponent<Issue2975StubEffect>();
        var settings = ScriptableObject.CreateInstance<EffectParticle>();
        settings.defaultLifeTime = 0.05f;
        settings.hideTime = 0.05f;

        EffectManager manager = CreateEffectManagerWithDatabase();
        var castData = new MagicCastData { TargetObjectId = 0 };

        manager.PlayResolvedVisual(instance, settings, castData, casterGo.transform);
        Assert.IsTrue(instance.gameObject.activeSelf);
        Assert.AreEqual(1, FxBudgetRegistry.ActiveT3);

        double waitUntil = EditorApplication.timeSinceStartup + settings.defaultLifeTime + settings.hideTime + 0.35f;
        while (EditorApplication.timeSinceStartup < waitUntil)
            yield return null;

        Assert.AreEqual(0, FxBudgetRegistry.ActiveT3);

        Object.DestroyImmediate(casterGo);
        Object.DestroyImmediate(manager.gameObject);
        Object.DestroyImmediate(settings);
    }

    [Test]
    public void Interleaved_BeginStarting_without_root_stamp_blocks_playback_gate()
    {
        var go = new GameObject("skill-visual-interleave");
        SkillCastVisualTag.BeginStarting(RemoteCaster, 1UL);
        SkillCastVisualTag.BeginStarting(RemoteCaster + 1, 2UL);
        SkillCastVisualTag.EndStarting();
        Assert.IsFalse(SkillCastVisualTag.TryRequireForPlayback(go, out _, out _));
    }

    [Test]
    public void Root_stamp_on_visual_before_play_survives_interleaved_BeginStarting()
    {
        var go = new GameObject("skill-visual-stamped");
        SkillCastVisualTag.Stamp(go, RemoteCaster, 7UL);
        SkillCastVisualTag.BeginStarting(RemoteCaster + 1, 99UL);
        SkillCastVisualTag.EndStarting();
        Assert.IsTrue(SkillCastVisualTag.TryRequireForPlayback(go, out int caster, out ulong generation));
        Assert.AreEqual(RemoteCaster, caster);
        Assert.AreEqual(7UL, generation);
    }

    static EffectManager CreateEffectManagerWithDatabase()
    {
        EffectDatabase database = AssetDatabase.LoadAssetAtPath<EffectDatabase>(EffectDatabase.GlobalEffectDatabasePath);
        Assert.NotNull(database, "GlobalEffect.asset");
        var host = new GameObject("effects-2975");
        host.SetActive(false);
        var manager = host.AddComponent<EffectManager>();
        manager.database = database;
        host.SetActive(true);
        return manager;
    }

    [Test]
    public void Fifty_T1_near_casters_all_pass_gate_with_zero_budget_skips()
    {
        const int count = 50;
        const int baseId = 2975100;
        for (int i = 0; i < count; i++)
            _tiers[baseId + i] = CrowdDetailTier.T1Near;

        for (int i = 0; i < count; i++)
        {
            Assert.IsTrue(
                SkillFxSpawnGate.TryAllowSpawn(baseId + i, 0, out SkillFxSpawnSkipReason reason),
                "casterIndex=" + i);
            Assert.AreEqual(SkillFxSpawnSkipReason.None, reason);
        }

        Assert.AreEqual(0, SkillFxSpawnGate.BudgetT2SkipCount);
        Assert.AreEqual(0, SkillFxSpawnGate.BudgetT3SkipCount);
        Assert.AreEqual(0, FxBudgetRegistry.ActiveT2);
        Assert.AreEqual(0, FxBudgetRegistry.ActiveT3);
    }

    [Test]
    public void Fifty_T3_casters_under_profile_cap_all_track_budget_then_release()
    {
        const int count = 50;
        const int baseId = 2975200;
        CrowdLodProfile profile = CrowdLodProfileCatalog.LoadActive();
        Assert.GreaterOrEqual(profile.maxConcurrentSkillFxT3, count);

        for (int i = 0; i < count; i++)
            _tiers[baseId + i] = CrowdDetailTier.T3Far;

        var tracked = new List<GameObject>(count);
        try
        {
            for (int i = 0; i < count; i++)
            {
                Assert.IsTrue(
                    SkillFxSpawnGate.TryAllowSpawn(baseId + i, 0, out SkillFxSpawnSkipReason reason),
                    "gate i=" + i);
                Assert.AreEqual(SkillFxSpawnSkipReason.None, reason);

                var fxGo = new GameObject("fx-t3-" + i);
                Assert.IsTrue(
                    FxBudgetEffectRelease.TryTrackSpawn(fxGo, baseId + i, highPriority: false),
                    "track i=" + i);
                tracked.Add(fxGo);
            }

            Assert.AreEqual(count, FxBudgetRegistry.ActiveT3);
            Assert.AreEqual(0, SkillFxSpawnGate.BudgetT3SkipCount);

            for (int i = 0; i < tracked.Count; i++)
                Object.DestroyImmediate(tracked[i]);

            Assert.AreEqual(0, FxBudgetRegistry.ActiveT3);
        }
        finally
        {
            for (int i = 0; i < tracked.Count; i++)
            {
                if (tracked[i] != null)
                    Object.DestroyImmediate(tracked[i]);
            }
            ReleaseAllBudgetSlots();
        }
    }

    [Test]
    public void Fifty_interleaved_pipeline_roots_stamp_before_play_survives_BeginStarting()
    {
        const int count = 50;
        const int baseId = 2975300;

        for (int i = 0; i < count; i++)
        {
            int casterId = baseId + i;
            ulong generation = (ulong)(i + 1);
            var go = new GameObject("skill-visual-" + casterId);
            SkillCastVisualTag.Stamp(go, casterId, generation);

            if (i % 3 == 0)
            {
                SkillCastVisualTag.BeginStarting(baseId + count + 1, 999UL);
                SkillCastVisualTag.EndStarting();
            }

            Assert.IsTrue(
                SkillCastVisualTag.TryRequireForPlayback(go, out int tagCaster, out ulong tagGen),
                "casterId=" + casterId);
            Assert.AreEqual(casterId, tagCaster);
            Assert.AreEqual(generation, tagGen);
            Object.DestroyImmediate(go);
        }
    }

    sealed class Issue2975StubEffect : BaseEffect
    {
        public override void SetProgress(float normalizedTime) { }

        public override void Play() { }
    }
}