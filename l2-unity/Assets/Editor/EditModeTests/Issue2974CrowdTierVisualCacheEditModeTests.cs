using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>#2974 / #3066: tier-dirty crowd visual apply and per-pawn renderer cache.</summary>
public sealed class Issue2974CrowdTierVisualCacheEditModeTests
{
    const int BaseId = 2_974_000;
    const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Static;

    static readonly MethodInfo StepTiersMethod =
        typeof(VisibilityManager).GetMethod("StepTiers", BindingFlags.Instance | BindingFlags.NonPublic);

    PlayerEntity _prevLocal;
    CameraController _prevCamera;
    GameObject _listenerGo;
    GameObject _camGo;
    GameObject _visGo;
    VisibilityManager _visibility;
    readonly List<GameObject> _pawnGos = new List<GameObject>();

    CrowdLodProfile _profile;

    [SetUp]
    public void SetUp()
    {
        _pawnGos.Clear();
        _prevLocal = DomainPacketServices.LocalPlayer;
        _prevCamera = CameraPacketServices.Controller;
        _profile = ScriptableObject.CreateInstance<CrowdLodProfile>();

        _listenerGo = new GameObject("2974-listener");
        _listenerGo.transform.position = Vector3.zero;
        var local = _listenerGo.AddComponent<PlayerEntity>();
        local.Identity = new EntityIdentity { Id = BaseId + 999 };
        DomainPacketServices.Bind(localPlayer: local);

        _camGo = new GameObject("2974-camera");
        Camera unityCam = _camGo.AddComponent<Camera>();
        unityCam.transform.position = new Vector3(0f, 8f, -12f);
        unityCam.transform.rotation = Quaternion.Euler(20f, 0f, 0f);
        var camera = _camGo.AddComponent<CameraController>();
        CameraPacketServices.Bind(camera: camera);

        _visGo = new GameObject("2974-visibility");
        _visibility = _visGo.AddComponent<VisibilityManager>();
    }

    [TearDown]
    public void TearDown()
    {
        for (int i = _pawnGos.Count - 1; i >= 0; i--)
        {
            if (_pawnGos[i] != null)
                Object.DestroyImmediate(_pawnGos[i]);
        }

        _pawnGos.Clear();
        VisibilityPacketServices.Bind(null);
        CameraPacketServices.Bind(camera: _prevCamera);
        DomainPacketServices.Bind(localPlayer: _prevLocal);
        PawnCrowdVisualCacheInvalidation.Clear();

        if (_visGo != null)
            Object.DestroyImmediate(_visGo);
        if (_camGo != null)
            Object.DestroyImmediate(_camGo);
        if (_listenerGo != null)
            Object.DestroyImmediate(_listenerGo);
        if (_profile != null)
            Object.DestroyImmediate(_profile);
    }

    [Test]
    public void Unchanged_tier_does_not_rebuild_renderer_cache()
    {
        PawnCrowdTierVisualCache cache = CreatePawnWithVisuals(BaseId + 1, Vector3.forward * 6f);

        cache.ApplyIfDirty(CrowdDetailTier.T1Near, _profile, keepAnimatorActive: false);
        int genAfterFirst = cache.CacheGeneration;

        cache.ApplyIfDirty(CrowdDetailTier.T1Near, _profile, keepAnimatorActive: false);
        cache.ApplyIfDirty(CrowdDetailTier.T1Near, _profile, keepAnimatorActive: false);

        Assert.AreEqual(genAfterFirst, cache.CacheGeneration);
        Assert.Greater(genAfterFirst, 0);
    }

    [Test]
    public void Tier_transition_applies_animator_and_skinned_policy()
    {
        PawnCrowdTierVisualCache cache = CreatePawnWithVisuals(BaseId + 2, Vector3.forward * 6f);
        Animator animator = cache.GetComponentInChildren<Animator>();
        SkinnedMeshRenderer smr = cache.GetComponentInChildren<SkinnedMeshRenderer>();

        cache.ApplyIfDirty(CrowdDetailTier.T3Far, _profile, keepAnimatorActive: false);
        Assert.IsTrue(smr.updateWhenOffscreen);
        Assert.AreEqual(AnimatorCullingMode.CullUpdateTransforms, animator.cullingMode);

        int genBeforeTransition = cache.CacheGeneration;
        cache.ApplyIfDirty(CrowdDetailTier.TCulled, _profile, keepAnimatorActive: false);
        Assert.AreEqual(genBeforeTransition, cache.CacheGeneration);
        Assert.IsFalse(smr.updateWhenOffscreen);
        Assert.AreEqual(AnimatorCullingMode.CullCompletely, animator.cullingMode);
    }

    [Test]
    public void Hierarchy_invalidation_rebuilds_cache_and_applies_new_renderer()
    {
        var entityGo = new GameObject("pawn-invalidate");
        entityGo.transform.position = Vector3.forward * 6f;
        _pawnGos.Add(entityGo);
        entityGo.AddComponent<Entity>();
        BuildBodyWithAnimatorAndSkinned(entityGo);

        PawnCrowdTierVisualCache cache = PawnCrowdTierVisualCache.GetOrCreate(entityGo.transform);
        cache.ApplyIfDirty(CrowdDetailTier.T1Near, _profile, keepAnimatorActive: false);
        int genBefore = cache.CacheGeneration;

        var extra = GameObject.CreatePrimitive(PrimitiveType.Cube);
        extra.transform.SetParent(entityGo.transform, false);
        Object.DestroyImmediate(extra.GetComponent<Collider>());
        PawnCrowdVisualCacheInvalidation.Bind(PawnCrowdTierVisualCache.NotifyHierarchyChanged);
        PawnCrowdVisualCacheInvalidation.NotifyHierarchyChanged(extra.transform);

        cache.ApplyIfDirty(CrowdDetailTier.T1Near, _profile, keepAnimatorActive: false);
        Assert.Greater(cache.CacheGeneration, genBefore);

        Renderer extraRenderer = extra.GetComponent<Renderer>();
        Assert.IsTrue(extraRenderer.forceRenderingOff == false || extraRenderer.enabled);
    }

    [Test]
    public void Destroyed_renderer_triggers_cache_rebuild_on_next_apply()
    {
        PawnCrowdTierVisualCache cache = CreatePawnWithVisuals(BaseId + 3, Vector3.forward * 6f);
        cache.ApplyIfDirty(CrowdDetailTier.T1Near, _profile, keepAnimatorActive: false);
        int genBefore = cache.CacheGeneration;

        var child = new GameObject("extra-mesh");
        child.transform.SetParent(cache.transform, false);
        child.AddComponent<MeshRenderer>();
        cache.InvalidateHierarchy();
        cache.ApplyIfDirty(CrowdDetailTier.T1Near, _profile, keepAnimatorActive: false);
        int genAfterChild = cache.CacheGeneration;

        Object.DestroyImmediate(child);
        cache.ApplyIfDirty(CrowdDetailTier.T1Near, _profile, keepAnimatorActive: false);
        Assert.Greater(cache.CacheGeneration, genAfterChild);
        Assert.Greater(genAfterChild, genBefore);
    }

    [Test]
    public void StepTiers_with_stable_tier_does_not_rebuild_pawn_visual_cache()
    {
        int pawnId = BaseId + 10;
        PawnCrowdTierVisualCache cache = CreatePawnWithVisuals(pawnId, new Vector3(6f, 0f, 5f));

        StepTiers(_visibility);
        int genAfterFirstStep = cache.CacheGeneration;

        for (int i = 0; i < 4; i++)
            StepTiers(_visibility);

        Assert.AreEqual(genAfterFirstStep, cache.CacheGeneration);
        Assert.Greater(genAfterFirstStep, 0);
    }

    PawnCrowdTierVisualCache CreatePawnWithVisuals(int entityId, Vector3 position)
    {
        var go = new GameObject("pawn-" + entityId);
        go.transform.position = position;
        _pawnGos.Add(go);
        BuildBodyWithAnimatorAndSkinned(go);
        PawnCrowdTierVisualCache cache = PawnCrowdTierVisualCache.GetOrCreate(go.transform);
        _visibility.Register(entityId, go.transform);
        return cache;
    }

    static void BuildBodyWithAnimatorAndSkinned(GameObject go)
    {
        var mesh = new Mesh { name = "body_m00" };
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one);
        go.AddComponent<Animator>();
        var smr = go.AddComponent<SkinnedMeshRenderer>();
        smr.sharedMesh = mesh;
    }

    static void StepTiers(VisibilityManager visibility)
    {
        Assert.IsNotNull(StepTiersMethod);
        StepTiersMethod.Invoke(visibility, null);
    }
}