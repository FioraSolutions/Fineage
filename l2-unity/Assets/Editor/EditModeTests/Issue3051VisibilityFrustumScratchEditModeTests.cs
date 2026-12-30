using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>#3051: StepTiers scratch length vs roster count — frustum cull and CountCulled must use active count.</summary>
public sealed class Issue3051VisibilityFrustumScratchEditModeTests
{
    const int BaseId = 3_051_000;
    const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Static;

    static readonly MethodInfo StepTiersMethod =
        typeof(VisibilityManager).GetMethod("StepTiers", BindingFlags.Instance | BindingFlags.NonPublic);

    static readonly MethodInfo CountCulledMethod =
        typeof(VisibilityManager).GetMethod("CountCulled", BindingFlags.Static | BindingFlags.NonPublic);

    PlayerEntity _prevLocal;
    CameraController _prevCamera;
    GameObject _listenerGo;
    GameObject _camGo;
    GameObject _visGo;
    VisibilityManager _visibility;
    readonly List<GameObject> _pawnGos = new List<GameObject>();

    [SetUp]
    public void SetUp()
    {
        _pawnGos.Clear();
        _prevLocal = DomainPacketServices.LocalPlayer;
        _prevCamera = CameraPacketServices.Controller;

        _listenerGo = new GameObject("3051-listener");
        _listenerGo.transform.position = Vector3.zero;
        var local = _listenerGo.AddComponent<PlayerEntity>();
        local.Identity = new EntityIdentity { Id = 3_051_999 };
        DomainPacketServices.Bind(localPlayer: local);

        _camGo = new GameObject("3051-gameplay-camera");
        Camera unityCam = _camGo.AddComponent<Camera>();
        unityCam.transform.position = new Vector3(0f, 8f, -12f);
        unityCam.transform.rotation = Quaternion.Euler(20f, 0f, 0f);
        _camera = _camGo.AddComponent<CameraController>();
        CameraPacketServices.Bind(camera: _camera);

        _visGo = new GameObject("3051-visibility-manager");
        _visibility = _visGo.AddComponent<VisibilityManager>();
    }

    CameraController _camera;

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

        if (_visGo != null)
            Object.DestroyImmediate(_visGo);
        if (_camGo != null)
            Object.DestroyImmediate(_camGo);
        if (_listenerGo != null)
            Object.DestroyImmediate(_listenerGo);
    }

    [Test]
    public void StepTiers_after_sixty_six_to_sixty_five_does_not_throw_and_CountCulled_ignores_stale_slot()
    {
        const int pawnCount = 66;
        var registeredIds = RegisterMany(pawnCount, nearPosition: new Vector3(5f, 0f, 5f));
        int lastId = registeredIds[pawnCount - 1];
        _pawnGos[pawnCount - 1].transform.position = BehindCameraPosition();

        StepTiers(_visibility);
        Assert.AreEqual(CrowdDetailTier.TCulled, _visibility.GetTier(lastId),
            "last pawn must be culled so scratch slot 65 holds TCulled before shrink");
        AssertFrustumPathRan(lastId);

        int removeId = registeredIds[0];
        _visibility.Unregister(removeId);
        registeredIds.RemoveAt(0);
        Assert.AreEqual(65, registeredIds.Count);

        CrowdDetailTier[] tierScratch = GetTierScratch();
        Assert.GreaterOrEqual(tierScratch.Length, 66, "scratch must stay oversized after shrink");
        Assert.AreEqual(CrowdDetailTier.TCulled, tierScratch[65],
            "stale culled value must remain at index 65 after swap-remove");

        StepTiers(_visibility);

        int rosterCulled = CountCulledOnRoster(registeredIds);
        tierScratch = GetTierScratch();
        int scratchCulledActive = InvokeCountCulled(tierScratch, 65);
        Assert.AreEqual(rosterCulled, scratchCulledActive,
            "CountCulled must not count stale TCulled at index 65");
        Assert.AreEqual(1, rosterCulled,
            "only the moved far pawn (ex-last) should remain culled among 65 tracked pawns");
        Assert.AreEqual(CrowdDetailTier.TCulled, _visibility.GetTier(lastId));
    }

    [Test]
    public void StepTiers_after_middle_unregister_preserves_visibility_for_swapped_pawn()
    {
        const int idA = BaseId + 10;
        const int idB = BaseId + 11;
        const int idC = BaseId + 12;

        GameObject goA = CreatePawn(idA, new Vector3(8f, 0f, 5f));
        GameObject goB = CreatePawn(idB, new Vector3(40f, 0f, 5f));
        GameObject goC = CreatePawn(idC, new Vector3(70f, 0f, 5f));

        StepTiers(_visibility);

        CrowdDetailTier tierA0 = _visibility.GetTier(idA);
        CrowdDetailTier tierC0 = _visibility.GetTier(idC);
        Assert.AreNotEqual(CrowdDetailTier.TCulled, tierA0);
        Assert.AreNotEqual(CrowdDetailTier.TCulled, tierC0);

        _visibility.Unregister(idB);
        _pawnGos.Remove(goB);
        Object.DestroyImmediate(goB);

        StepTiers(_visibility);

        Assert.AreEqual(tierA0, _visibility.GetTier(idA), "swap-remove must not corrupt remaining pawn A");
        Assert.AreEqual(tierC0, _visibility.GetTier(idC), "pawn C swapped into middle slot keeps its tier");
    }

    [Test]
    public void StepTiers_sixty_six_to_zero_to_ten_does_not_throw()
    {
        List<int> ids = RegisterMany(66, new Vector3(4f, 0f, 4f));
        StepTiers(_visibility);

        for (int i = 0; i < ids.Count; i++)
            _visibility.Unregister(ids[i]);
        StepTiers(_visibility);
        Assert.AreEqual(0, FineageVisibilityPawnCountRegistry.Read());

        for (int i = 0; i < 10; i++)
            CreatePawn(BaseId + 200 + i, new Vector3(6f + i * 0.1f, 0f, 6f));

        StepTiers(_visibility);
        Assert.AreEqual(10, FineageVisibilityPawnCountRegistry.Read());
    }

    [Test]
    public void StepTiers_pawn_reappears_in_view_after_roster_shrink()
    {
        const int wandererId = BaseId + 50;
        const int extraId = BaseId + 51;

        GameObject wanderer = CreatePawn(wandererId, BehindCameraPosition());
        for (int i = 0; i < 64; i++)
            CreatePawn(BaseId + 100 + i, new Vector3(3f, 0f, 4f));
        CreatePawn(extraId, new Vector3(4f, 0f, 4f));

        StepTiers(_visibility);
        Assert.AreEqual(CrowdDetailTier.TCulled, _visibility.GetTier(wandererId));
        AssertFrustumPathRan(wandererId);

        _visibility.Unregister(extraId);
        StepTiers(_visibility);
        Assert.AreEqual(CrowdDetailTier.TCulled, _visibility.GetTier(wandererId));

        wanderer.transform.position = new Vector3(6f, 0f, 8f);
        StepTiers(_visibility);

        Assert.AreNotEqual(CrowdDetailTier.TCulled, _visibility.GetTier(wandererId),
            "post-shrink tier pass must still update pawns that re-enter the camera frustum");
    }

    List<int> RegisterMany(int count, Vector3 nearPosition)
    {
        var ids = new List<int>(count);
        for (int i = 0; i < count; i++)
        {
            int id = BaseId + i;
            CreatePawn(id, nearPosition);
            ids.Add(id);
        }

        return ids;
    }

    GameObject CreatePawn(int entityId, Vector3 position)
    {
        var go = new GameObject("pawn-" + entityId);
        go.transform.position = position;
        _pawnGos.Add(go);
        _visibility.Register(entityId, go.transform);
        return go;
    }

    static Vector3 BehindCameraPosition()
    {
        Camera cam = CameraPacketServices.Controller != null
            ? CameraPacketServices.Controller.GetComponent<Camera>()
            : null;
        Assert.IsNotNull(cam, "gameplay Camera required so ApplyPawnFrustumCull does not return early");
        Vector3 back = -cam.transform.forward;
        return cam.transform.position + back * 40f;
    }

    static void StepTiers(VisibilityManager visibility)
    {
        Assert.IsNotNull(StepTiersMethod);
        StepTiersMethod.Invoke(visibility, null);
    }

    static int InvokeCountCulled(CrowdDetailTier[] tiers, int count) =>
        (int)CountCulledMethod.Invoke(null, new object[] { tiers, count });

    CrowdDetailTier[] GetTierScratch()
    {
        FieldInfo field = typeof(VisibilityManager).GetField("_tierScratch", F);
        return (CrowdDetailTier[])field.GetValue(_visibility);
    }

    int CountCulledOnRoster(IReadOnlyList<int> entityIds)
    {
        int n = 0;
        for (int i = 0; i < entityIds.Count; i++)
        {
            if (_visibility.GetTier(entityIds[i]) == CrowdDetailTier.TCulled)
                n++;
        }

        return n;
    }

    void AssertFrustumPathRan(int entityId)
    {
        VisibilityCullReason reason = _visibility.GetCullReason(entityId);
        Assert.IsTrue(
            reason == VisibilityCullReason.Camera || reason == VisibilityCullReason.Distance,
            "culled pawn must have gone through distance or camera cull, not an early-out without camera");
    }
}