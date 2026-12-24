using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class NpcModelStoreEditModeTests
{
    const string GremlinMesh = "LineageMonsters.gremlin_m00";
    const string UnknownMesh = "LineageMonsters.unknown_m99";

    ModelTable _models;
    ModelTable _savedBinding;
    NpcModelStore _store;

    [SetUp]
    public void SetUp()
    {
        _models = new ModelTable();
        _savedBinding = TablePacketServices.Models;
        TablePacketServices.Bind(models: _models);
        NpcDecoEffectsTable deco = TablePacketServices.NpcDecoEffects;
        deco.Initialize();
        TablePacketServices.NpcGrps.Initialize(deco);
        _models.BuildNpcMaterialCatalog();

        _store = new NpcModelStore(_models);
    }

    [TearDown]
    public void TearDown()
    {
        TablePacketServices.RestoreModelsBinding(_savedBinding);
        NpcPrefabIndex.ClearForTests();
    }

    [UnityTest]
    public IEnumerator EnsureLoaded_deduplicates_parallel_requests_and_single_load()
    {
        Assume.That(NpcPrefabIndex.TryGetResourcesPath(GremlinMesh, out _), "gremlin must be indexed");

        var a = _store.EnsureLoaded(GremlinMesh);
        var b = _store.EnsureLoaded(GremlinMesh);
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

        Assert.AreEqual(1, _store.StartedLoadCount);
        Assert.IsTrue(_models.TryGetLoadedNpcPrefab(GremlinMesh, out GameObject prefab) && prefab != null);
        Assert.IsTrue(NpcPrefabResources.LooksLikeNpcPrefab(prefab));
    }

    [UnityTest]
    public IEnumerator Cancelled_first_waiter_does_not_block_second_load()
    {
        Assume.That(NpcPrefabIndex.TryGetResourcesPath(GremlinMesh, out _), "gremlin must be indexed");

        var first = _store.EnsureLoaded(GremlinMesh);
        first.MoveNext();

        var second = _store.EnsureLoaded(GremlinMesh);
        bool secondDone = false;
        while (!secondDone)
        {
            secondDone = !second.MoveNext();
            yield return null;
        }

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
        yield return _store.EnsureLoaded(UnknownMesh);
        Assert.IsTrue(_store.IsKnownMiss(UnknownMesh));

        var noop = _store.EnsureLoaded(UnknownMesh);
        bool done = false;
        while (!done)
        {
            done = !noop.MoveNext();
            yield return null;
        }

        _store.Reset();
        Assert.IsFalse(_store.IsKnownMiss(UnknownMesh));

        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("\\[NpcModelStore\\] no index entry"));
        yield return _store.EnsureLoaded(UnknownMesh);
    }
}