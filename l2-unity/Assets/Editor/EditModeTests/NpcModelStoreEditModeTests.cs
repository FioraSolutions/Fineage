using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class NpcModelStoreEditModeTests
{
    const string GremlinMesh = "LineageMonsters.gremlin_m00";
    const string AngelMesh = "LineageMonsters.angel_m00";
    const string UnknownMesh = "LineageMonsters.unknown_m99";

    ModelTable _models;
    ModelTable _savedBinding;
    EditModeNpcMetaTablesBootstrap.SavedBindings _savedNpcMeta;
    NpcModelStore _store;

    [SetUp]
    public void SetUp()
    {
        _savedNpcMeta = EditModeNpcMetaTablesBootstrap.CaptureBindings();
        _models = new ModelTable();
        _savedBinding = TablePacketServices.Models;
        TablePacketServices.Bind(models: _models);
        EditModeNpcMetaTablesBootstrap.BindFreshAndInitialize();
        _models.BuildNpcMaterialCatalog();

        _store = new NpcModelStore(_models);
    }

    [TearDown]
    public void TearDown()
    {
        TablePacketServices.RestoreModelsBinding(_savedBinding);
        EditModeNpcMetaTablesBootstrap.RestoreBindings(_savedNpcMeta);
        NpcPrefabIndex.ClearForTests();
    }

    [UnityTest]
    public IEnumerator EnsureLoaded_deduplicates_parallel_requests_and_single_load()
    {
        Assume.That(NpcPrefabIndex.TryGetResourcesPath(GremlinMesh, out _), "gremlin must be indexed");

        var a = _store.EnsureLoaded(GremlinMesh);
        var b = _store.EnsureLoaded(GremlinMesh);
        yield return StepEnumerators(a, b);

        Assert.AreEqual(1, _store.StartedLoadCount);
        Assert.IsTrue(_models.TryGetLoadedNpcPrefab(GremlinMesh, out GameObject prefab) && prefab != null);
        Assert.IsTrue(NpcPrefabResources.LooksLikeNpcPrefab(prefab));
    }

    [UnityTest]
    public IEnumerator EnsureLoaded_angel_m00_loads_npc_prefab_despite_fbx_beside_stem()
    {
        Assume.That(NpcPrefabIndex.TryGetResourcesPath(AngelMesh, out string path));
        StringAssert.Contains("angel_m00_npc", path);

        yield return StepEnsureLoaded(AngelMesh);
        Assert.IsTrue(_models.TryGetLoadedNpcPrefab(AngelMesh, out GameObject prefab) && prefab != null);
        Assert.IsTrue(NpcPrefabResources.LooksLikeNpcPrefab(prefab));
    }

    [UnityTest]
    public IEnumerator Cancelled_first_waiter_does_not_block_second_load()
    {
        Assume.That(NpcPrefabIndex.TryGetResourcesPath(GremlinMesh, out _), "gremlin must be indexed");

        var first = _store.EnsureLoaded(GremlinMesh);
        first.MoveNext();

        yield return StepEnsureLoaded(GremlinMesh);
        Assert.IsTrue(_models.TryGetLoadedNpcPrefab(GremlinMesh, out GameObject prefab) && prefab != null);
        Assert.AreEqual(1, _store.StartedLoadCount);
    }

    [UnityTest]
    public IEnumerator Reset_memoizes_miss_and_clears_on_reset()
    {
        NpcPrefabIndex.ClearForTests();
        NpcPrefabIndex.LoadFromJson("{\"entries\":[]}", "test://empty");
        _store.Reset();

        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("\\[NpcModelStore\\] no index entry"));
        yield return StepEnsureLoaded(UnknownMesh);
        Assert.IsTrue(_store.IsKnownMiss(UnknownMesh));

        var noop = _store.EnsureLoaded(UnknownMesh);
        yield return StepEnumerator(noop);

        _store.Reset();
        Assert.IsFalse(_store.IsKnownMiss(UnknownMesh));

        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("\\[NpcModelStore\\] no index entry"));
        yield return StepEnsureLoaded(UnknownMesh);
    }

    IEnumerator StepEnsureLoaded(string mesh) => StepEnumerator(_store.EnsureLoaded(mesh));

    static IEnumerator StepEnumerator(IEnumerator routine)
    {
        bool done = false;
        while (!done)
        {
            done = !routine.MoveNext();
            yield return null;
        }
    }

    static IEnumerator StepEnumerators(IEnumerator a, IEnumerator b)
    {
        bool aDone = false;
        bool bDone = false;
        while (!aDone || !bDone)
        {
            if (!aDone)
                aDone = !a.MoveNext();
            if (!bDone)
                bDone = !b.MoveNext();
            yield return null;
        }
    }
}