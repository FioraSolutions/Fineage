using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>#2971: draw-tier FX vs hear-range audio; EffectManager choke; VisibilityManager cull reasons.</summary>
public sealed class Issue2971SensoryGateEditModeTests
{
    const int NormalImpactEffectId = 99997;

    readonly Dictionary<int, CrowdDetailTier> _tiers = new Dictionary<int, CrowdDetailTier>();
    CrowdDetailTier _getTier(int id) =>
        _tiers.TryGetValue(id, out CrowdDetailTier tier) ? tier : CrowdDetailTier.T1Near;

    PlayerEntity _prevLocal;
    GameObject _listenerGo;
    VisibilityManager _visibility;
    GameObject _visGo;

    [SetUp]
    public void SetUp()
    {
        _tiers.Clear();
        VisibilityTierRegistry.Bind(_getTier, _ => true);
        _prevLocal = DomainPacketServices.LocalPlayer;
        LevelUpCelebrationCoalescing.ResetForEditModeTests();

        _listenerGo = new GameObject("listener");
        _listenerGo.transform.position = Vector3.zero;
        var local = _listenerGo.AddComponent<PlayerEntity>();
        local.Identity = new EntityIdentity { Id = 2971001 };
        DomainPacketServices.Bind(localPlayer: local);
    }

    [TearDown]
    public void TearDown()
    {
        TearDownVisibility();
        VisibilityTierRegistry.Clear();
        DomainPacketServices.Bind(localPlayer: _prevLocal);
        if (_listenerGo != null)
            Object.DestroyImmediate(_listenerGo);
        LevelUpCelebrationCoalescing.ResetForEditModeTests();
    }

    VisibilityManager CreateBoundVisibilityManager()
    {
        _visGo = new GameObject("visibility-manager");
        _visibility = _visGo.AddComponent<VisibilityManager>();
        VisibilityPacketServices.Bind(_visibility);
        VisibilityTierRegistry.Bind(_visibility.GetTier, _visibility.ShouldShowNameplate, () => _visibility.HistogramLine);
        return _visibility;
    }

    void TearDownVisibility()
    {
        VisibilityPacketServices.Bind(null);
        if (_visGo != null)
        {
            Object.DestroyImmediate(_visGo);
            _visGo = null;
            _visibility = null;
        }
    }

    [Test]
    public void Unknown_entity_id_is_not_treated_as_culled_for_effects()
    {
        Assert.AreEqual(CrowdDetailTier.T1Near, VisibilityTierRegistry.GetTier(999888777));
        Assert.IsTrue(WorldShortEffectVisibility.IsEntityDrawVisible(999888777));
        CreateBoundVisibilityManager();
        Assert.AreEqual(CrowdDetailTier.T1Near, VisibilityPacketServices.GetTier(999888777));
        Assert.AreEqual(VisibilityCullReason.None, VisibilityPacketServices.GetCullReason(999888777));
    }

    [Test]
    public void Effects_use_draw_tier_sound_uses_hear_only()
    {
        VisibilityManager vis = CreateBoundVisibilityManager();
        const int offScreenNear = 2971002;
        var pawnGo = new GameObject("off-screen-near");
        pawnGo.transform.position = new Vector3(10f, 0f, 0f);
        vis.Register(offScreenNear, pawnGo.transform);
        SetTierViaReflection(vis, offScreenNear, CrowdDetailTier.TCulled, VisibilityCullReason.Camera);

        Assert.IsFalse(WorldShortEffectVisibility.ShouldShowOnCaster(offScreenNear));
        Assert.IsTrue(VisibilityPacketServices.ShouldPlayWorldAudio(offScreenNear, pawnGo.transform.position));
        Object.DestroyImmediate(pawnGo);
    }

    [Test]
    public void Distance_culled_pawn_blocks_both_when_beyond_hear()
    {
        VisibilityManager vis = CreateBoundVisibilityManager();
        const int farId = 2971003;
        var pawnGo = new GameObject("far");
        pawnGo.transform.position = new Vector3(120f, 0f, 0f);
        vis.Register(farId, pawnGo.transform);
        SetTierViaReflection(vis, farId, CrowdDetailTier.TCulled, VisibilityCullReason.Distance);

        Assert.IsFalse(WorldShortEffectVisibility.ShouldShowOnCaster(farId));
        Assert.IsFalse(VisibilityPacketServices.ShouldPlayWorldAudio(farId, pawnGo.transform.position));
        Assert.AreEqual(VisibilityCullReason.Distance, VisibilityPacketServices.GetCullReason(farId));
        Object.DestroyImmediate(pawnGo);
    }

    [Test]
    public void Impact_fx_checks_target_caster_or_either_end_for_cast()
    {
        const int culled = 2971004;
        const int visible = 2971005;
        _tiers[culled] = CrowdDetailTier.TCulled;
        _tiers[visible] = CrowdDetailTier.T1Near;

        Assert.IsFalse(WorldShortEffectVisibility.ShouldShowImpactOnTarget(culled));
        Assert.IsTrue(WorldShortEffectVisibility.ShouldShowImpactOnTarget(visible));
        Assert.IsFalse(WorldShortEffectVisibility.ShouldShowCastOrProjectile(culled, culled));
        Assert.IsFalse(WorldShortEffectVisibility.ShouldShowCastOrProjectile(culled, 0));
        Assert.IsTrue(WorldShortEffectVisibility.ShouldShowCastOrProjectile(culled, visible));
    }

    [Test]
    public void EffectManager_PlayerImpactEffect_spawns_only_when_target_draw_visible()
    {
        const int culledTarget = 2971006;
        const int visibleTarget = 2971007;
        _tiers[culledTarget] = CrowdDetailTier.TCulled;
        _tiers[visibleTarget] = CrowdDetailTier.T1Near;

        var manager = CreateEffectManagerWithDatabase();
        try
        {
            int proxiesBefore = CountHitPointProxies();

            manager.PlayerImpactEffect(
                id: NormalImpactEffectId,
                point: Vector3.one,
                impactDirection: Vector3.forward,
                targetEntityId: culledTarget);

            Assert.AreEqual(proxiesBefore, CountHitPointProxies());

            manager.PlayerImpactEffect(
                id: NormalImpactEffectId,
                point: Vector3.one * 2f,
                impactDirection: Vector3.forward,
                targetEntityId: visibleTarget);

            Assert.AreEqual(proxiesBefore + 1, CountHitPointProxies());
        }
        finally
        {
            Object.DestroyImmediate(manager.gameObject);
        }
    }

    [UnityTest]
    public IEnumerator PlayResolvedVisual_hidden_caster_suppresses_and_schedules_destroy()
    {
        const int culledCaster = 2971008;
        _tiers[culledCaster] = CrowdDetailTier.TCulled;

        var casterGo = new GameObject("culled-caster");
        var caster = casterGo.AddComponent<NpcEntity>();
        caster.Identity = new EntityIdentity { Id = culledCaster };

        var stubGo = new GameObject("stub-fx");
        var instance = stubGo.AddComponent<SensoryGateStubEffect>();
        var settings = ScriptableObject.CreateInstance<EffectParticle>();
        settings.defaultLifeTime = 0.05f;
        settings.hideTime = 0.05f;

        var manager = CreateEffectManagerWithDatabase();
        var castData = new MagicCastData { TargetObjectId = 0 };

        manager.PlayResolvedVisual(instance, settings, castData, casterGo.transform);

        Assert.IsFalse(instance.gameObject.activeSelf);
        Assert.IsNotNull(instance);

        double waitUntil = EditorApplication.timeSinceStartup + settings.defaultLifeTime + settings.hideTime + 0.25f;
        while (EditorApplication.timeSinceStartup < waitUntil)
            yield return null;

        Assert.IsTrue(instance == null);

        Object.DestroyImmediate(casterGo);
        Object.DestroyImmediate(manager.gameObject);
        Object.DestroyImmediate(settings);
    }

    [Test]
    public void LevelUp_coalesces_and_uses_hear_not_draw_for_remote_audio()
    {
        const int remoteId = 2971007;
        var remoteGo = new GameObject("remote-level");
        remoteGo.transform.position = new Vector3(10f, 0f, 0f);
        var remote = remoteGo.AddComponent<NpcEntity>();
        remote.Identity = new EntityIdentity { Id = remoteId };
        _tiers[remoteId] = CrowdDetailTier.TCulled;

        Assert.IsTrue(LevelUpCelebrationCoalescing.TryConsume(remoteId));
        Assert.IsFalse(LevelUpCelebrationCoalescing.TryConsume(remoteId));

        int rangedCalls = 0;
        var prevRanged = InterludeSfxBridge.PlayClipAtRanged;
        var prevLoad = InterludeSfxBridge.LoadClip;
        InterludeSfxBridge.PlayClipAtRanged = (clip, pos, cat, vol, listener, ownerId, slot, rad) => rangedCalls++;
        InterludeSfxBridge.LoadClip = _ => AudioClip.Create("lvl", 100, 1, 1000, false);

        bool played = LevelUpCelebrationAudio.TryPlay(remoteGo.transform.position, isLocalHero: false);

        InterludeSfxBridge.PlayClipAtRanged = prevRanged;
        InterludeSfxBridge.LoadClip = prevLoad;

        Assert.IsTrue(played);
        Assert.AreEqual(1, rangedCalls);
        Assert.AreEqual(LevelUpCelebrationAudio.LevelUpSoundRadiusUu, 250f, 0.01f);

        Object.DestroyImmediate(remoteGo);
    }

    static EffectManager CreateEffectManagerWithDatabase()
    {
        EffectDatabase database = AssetDatabase.LoadAssetAtPath<EffectDatabase>(EffectDatabase.GlobalEffectDatabasePath);
        Assert.NotNull(database, "GlobalEffect.asset");

        var fxGo = new GameObject("effect-manager");
        fxGo.SetActive(false);
        var manager = fxGo.AddComponent<EffectManager>();
        manager.database = database;
        fxGo.SetActive(true);
        return manager;
    }

    static int CountHitPointProxies()
    {
        int count = 0;
        GameObject[] all = Resources.FindObjectsOfTypeAll<GameObject>();
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && all[i].name == "HitPointProxy")
                count++;
        }

        return count;
    }

    static void SetTierViaReflection(
        VisibilityManager visibility,
        int entityId,
        CrowdDetailTier tier,
        VisibilityCullReason reason)
    {
        FieldInfo tierField = typeof(VisibilityManager).GetField("_tierById", BindingFlags.Instance | BindingFlags.NonPublic);
        FieldInfo reasonField = typeof(VisibilityManager).GetField("_cullReasonById", BindingFlags.Instance | BindingFlags.NonPublic);
        var tierMap = (Dictionary<int, CrowdDetailTier>)tierField.GetValue(visibility);
        var reasonMap = (Dictionary<int, VisibilityCullReason>)reasonField.GetValue(visibility);
        tierMap[entityId] = tier;
        if (tier == CrowdDetailTier.TCulled)
            reasonMap[entityId] = reason;
        else
            reasonMap.Remove(entityId);
    }

    sealed class SensoryGateStubEffect : BaseEffect
    {
        public override void SetProgress(float normalizedTime) { }

        public override void Play() { }
    }
}