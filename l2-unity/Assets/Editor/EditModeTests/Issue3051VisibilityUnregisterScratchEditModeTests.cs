using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>#3051: StepTiers scratch stays aligned with roster indices after swap-remove on <see cref="VisibilityManager.Unregister"/>.</summary>
public sealed class Issue3051VisibilityUnregisterScratchEditModeTests
{
    const int BaseId = 3_051_500;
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

    [SetUp]
    public void SetUp()
    {
        _pawnGos.Clear();
        _prevLocal = DomainPacketServices.LocalPlayer;
        _prevCamera = CameraPacketServices.Controller;

        _listenerGo = new GameObject("3051-unreg-listener");
        _listenerGo.transform.position = Vector3.zero;
        var local = _listenerGo.AddComponent<PlayerEntity>();
        local.Identity = new EntityIdentity { Id = BaseId + 999 };
        DomainPacketServices.Bind(localPlayer: local);

        _camGo = new GameObject("3051-unreg-camera");
        Camera unityCam = _camGo.AddComponent<Camera>();
        unityCam.transform.position = new Vector3(0f, 8f, -12f);
        unityCam.transform.rotation = Quaternion.Euler(20f, 0f, 0f);
        var camera = _camGo.AddComponent<CameraController>();
        CameraPacketServices.Bind(camera: camera);

        _visGo = new GameObject("3051-unreg-visibility");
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

        if (_visGo != null)
            Object.DestroyImmediate(_visGo);
        if (_camGo != null)
            Object.DestroyImmediate(_camGo);
        if (_listenerGo != null)
            Object.DestroyImmediate(_listenerGo);
    }

    [Test]
    public void Unregister_first_middle_and_last_keeps_scratch_entity_id_aligned_before_step_tiers()
    {
        int idFirst = BaseId + 1;
        int idMiddle = BaseId + 2;
        int idLast = BaseId + 3;

        CreatePawn(idFirst, new Vector3(6f, 0f, 5f));
        CreatePawn(idMiddle, new Vector3(8f, 0f, 5f));
        CreatePawn(idLast, new Vector3(10f, 0f, 5f));

        StepTiers(_visibility);
        AssertScratchEntityIdMatchesRoster();

        _visibility.Unregister(idFirst);
        AssertScratchSlotMatchesRoster(0, idLast);
        Assert.AreEqual(2, FineageVisibilityPawnCountRegistry.Read());

        _visibility.Unregister(idMiddle);
        Assert.AreEqual(1, FineageVisibilityPawnCountRegistry.Read());
        AssertScratchSlotMatchesRoster(0, idLast);

        _visibility.Unregister(idLast);
        Assert.AreEqual(0, FineageVisibilityPawnCountRegistry.Read());
    }

    [Test]
    public void Unregister_several_pawns_same_frame_then_step_tiers_keeps_tiers_consistent()
    {
        List<int> ids = RegisterMany(5, new Vector3(7f, 0f, 6f));
        StepTiers(_visibility);

        var tiersBefore = new Dictionary<int, CrowdDetailTier>();
        for (int i = 0; i < ids.Count; i++)
            tiersBefore[ids[i]] = _visibility.GetTier(ids[i]);

        _visibility.Unregister(ids[1]);
        _visibility.Unregister(ids[3]);
        Assert.AreEqual(3, FineageVisibilityPawnCountRegistry.Read());

        StepTiers(_visibility);

        Assert.AreEqual(tiersBefore[ids[0]], _visibility.GetTier(ids[0]));
        Assert.AreEqual(tiersBefore[ids[2]], _visibility.GetTier(ids[2]));
        Assert.AreEqual(tiersBefore[ids[4]], _visibility.GetTier(ids[4]));
        AssertScratchEntityIdMatchesRoster();
    }

    [Test]
    public void Unregister_then_immediate_register_updates_registry_and_step_tiers()
    {
        const int oldId = BaseId + 20;
        const int newId = BaseId + 21;

        CreatePawn(oldId, new Vector3(5f, 0f, 7f));
        StepTiers(_visibility);

        _visibility.Unregister(oldId);
        _pawnGos.RemoveAll(go => go != null && go.name == "pawn-" + oldId);
        CreatePawn(newId, new Vector3(6f, 0f, 7f));

        Assert.AreEqual(1, FineageVisibilityPawnCountRegistry.Read());
        AssertScratchSlotMatchesRoster(0, newId);

        StepTiers(_visibility);
        Assert.AreNotEqual(CrowdDetailTier.TCulled, _visibility.GetTier(newId));
        Assert.AreEqual(1, FineageVisibilityPawnCountRegistry.Read());
    }

    void AssertScratchSlotMatchesRoster(int rosterIndex, int expectedEntityId)
    {
        int scratchId = GetEntityIdScratch()[rosterIndex];
        Assert.AreEqual(expectedEntityId, scratchId,
            "scratch entity id must follow swap-remove before the next StepTiers refill");
        Assert.AreEqual(expectedEntityId, GetRosterEntityId(rosterIndex));
    }

    void AssertScratchEntityIdMatchesRoster()
    {
        int count = FineageVisibilityPawnCountRegistry.Read();
        int[] entityIds = GetEntityIdScratch();
        for (int i = 0; i < count; i++)
        {
            Assert.AreEqual(GetRosterEntityId(i), entityIds[i],
                "active scratch entity ids must match roster order at index " + i);
        }
    }

    List<int> RegisterMany(int count, Vector3 position)
    {
        var ids = new List<int>(count);
        for (int i = 0; i < count; i++)
        {
            int id = BaseId + 100 + i;
            CreatePawn(id, position);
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

    static void StepTiers(VisibilityManager visibility)
    {
        Assert.IsNotNull(StepTiersMethod);
        StepTiersMethod.Invoke(visibility, null);
    }

    int[] GetEntityIdScratch()
    {
        FieldInfo field = typeof(VisibilityManager).GetField("_entityIdsScratch", F);
        return (int[])field.GetValue(_visibility);
    }

    int GetRosterEntityId(int rosterIndex)
    {
        FieldInfo entriesField = typeof(VisibilityManager).GetField("_entries", F);
        var list = (System.Collections.IList)entriesField.GetValue(_visibility);
        object entry = list[rosterIndex];
        FieldInfo idField = entry.GetType().GetField("Id", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        return (int)idField.GetValue(entry);
    }
}