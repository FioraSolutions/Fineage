using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class NpcModelStoreEditModeTests
{
    const string GremlinMesh = "LineageMonsters.gremlin_m00";

    GameObject _host;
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
        _models.CacheDeferredNpcs();

        _host = new GameObject("NpcModelStoreTestHost");
        _store = new NpcModelStore(_models);
        _store.BindCoroutineHost(_host.AddComponent<NpcModelStoreTestHost>());
    }

    [TearDown]
    public void TearDown()
    {
        if (_host != null)
            Object.DestroyImmediate(_host);
        TablePacketServices.RestoreModelsBinding(_savedBinding);
        NpcPrefabIndex.ClearForTests();
    }

    [UnityTest]
    public IEnumerator EnsureLoaded_deduplicates_parallel_requests()
    {
        Assume.That(
            NpcPrefabIndex.TryGetResourcesPath(GremlinMesh, out _),
            "gremlin must be indexed");

        int completed = 0;
        _host.GetComponent<NpcModelStoreTestHost>().StartCoroutine(_store.EnsureLoaded(GremlinMesh));
        _host.GetComponent<NpcModelStoreTestHost>().StartCoroutine(WaitTwice(_store, GremlinMesh, () => completed++));
        float deadline = Time.realtimeSinceStartup + 5f;
        while (completed < 1 && Time.realtimeSinceStartup < deadline)
            yield return null;

        Assert.AreEqual(1, completed);
        Assert.IsTrue(_models.TryGetLoadedNpcPrefab(GremlinMesh, out GameObject prefab) && prefab != null);
    }

    [UnityTest]
    public IEnumerator Reset_memoizes_miss_after_failed_load()
    {
        NpcPrefabIndex.ClearForTests();
        NpcPrefabIndex.LoadFromJson("{\"entries\":[]}", "test://empty");
        _store.Reset();

        yield return _store.EnsureLoaded("LineageMonsters.unknown_m99");
        Assert.IsTrue(_store.IsKnownMiss("LineageMonsters.unknown_m99"));

        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("\\[NpcModelStore\\] no index entry"));
        yield return _store.EnsureLoaded("LineageMonsters.unknown_m99");
    }

    static IEnumerator WaitTwice(NpcModelStore store, string mesh, System.Action onDone)
    {
        yield return store.EnsureLoaded(mesh);
        yield return store.EnsureLoaded(mesh);
        onDone?.Invoke();
    }

    sealed class NpcModelStoreTestHost : MonoBehaviour { }
}