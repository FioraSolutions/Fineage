using NUnit.Framework;
using UnityEngine;

public sealed class EntitySpawnResolveEditModeTests
{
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

    [Test]
    public void TryResolveNpc_defers_indexed_primary_mesh_without_substitution()
    {
        Assume.That(
            NpcPrefabIndex.TryGetResourcesPath("LineageMonsters.gremlin_m00", out _),
            "gremlin must be indexed");

        var identity = new EntityIdentity { Id = 42, NpcId = 20001 };
        bool ok = EntitySpawnShared.TryResolveNpc(
            identity,
            TablePacketServices.NpcGrps,
            TablePacketServices.NpcNames,
            _models,
            _store,
            out NpcSpawnRequest request);

        Assert.IsTrue(ok);
        Assert.IsNull(request.Prefab);
        Assert.AreEqual("LineageMonsters.gremlin_m00", request.ResolvedMesh);
    }
}