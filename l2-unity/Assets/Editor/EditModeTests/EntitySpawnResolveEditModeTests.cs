using NUnit.Framework;
using UnityEngine;

public sealed class EntitySpawnResolveEditModeTests
{
    ModelTable _models;
    ModelTable _savedBinding;
    NpcgrpTable _npcGrps;
    NpcModelStore _store;

    [SetUp]
    public void SetUp()
    {
        _models = new ModelTable();
        _savedBinding = TablePacketServices.Models;
        TablePacketServices.Bind(models: _models);
        var deco = new NpcDecoEffectsTable();
        deco.Initialize();
        _npcGrps = new NpcgrpTable();
        _npcGrps.Initialize(deco);
        TablePacketServices.Bind(npcDecoEffects: deco, npcGrps: _npcGrps);
        _models.BuildNpcMaterialCatalog();
        _store = new NpcModelStore(_models);
    }

    [TearDown]
    public void TearDown()
    {
        TablePacketServices.RestoreModelsBinding(_savedBinding);
        NpcPrefabIndex.ClearForTests();
    }

    [Test]
    public void TryResolveNpc_defers_indexed_primary_mesh_without_substitution()
    {
        Assume.That(
            NpcPrefabIndex.TryGetResourcesPath("LineageMonsters.gremlin_m00", out _),
            "gremlin must be indexed");

        var identity = new EntityIdentity { Id = 42, NpcId = 20001 };
        bool ok = EntitySpawnShared.TryResolveNpc(
            identity,
            _npcGrps,
            TablePacketServices.NpcNames,
            _models,
            _store,
            out NpcSpawnRequest request);

        Assert.IsTrue(ok);
        Assert.IsNull(request.Prefab);
        Assert.AreEqual("LineageMonsters.gremlin_m00", request.ResolvedMesh);
    }
}