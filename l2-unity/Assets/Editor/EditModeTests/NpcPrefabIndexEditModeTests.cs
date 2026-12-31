using System.IO;
using NUnit.Framework;
using UnityEngine;

public sealed class NpcPrefabIndexEditModeTests
{
    [TearDown]
    public void TearDown() => NpcPrefabIndex.ClearForTests();

    [Test]
    public void TryGetResourcesPath_resolves_indexed_gremlin_mesh()
    {
        string path = Path.Combine(Application.streamingAssetsPath, NpcPrefabIndex.RelativePath);
        Assume.That(File.Exists(path), "NpcPrefabIndex.json missing — run scripts/gen_npc_prefab_index.py");
        NpcPrefabIndex.ClearForTests();
        Assert.IsTrue(
            NpcPrefabIndex.TryGetResourcesPath("LineageMonsters.gremlin_m00", out string resourcesPath));
        StringAssert.StartsWith("Data/", resourcesPath);
    }

    [Test]
    public void Issue3121_case_mismatch_npc_meshes_resolve_and_load_prefab()
    {
        NpcPrefabIndex.ClearForTests();
        AssertIndexedMeshLoads("LineageNPCs.a_fighterguild_master_Mhuman_m00");
        AssertIndexedMeshLoads("LineageNPCs.a_common_peopleB_FHuman_m00");
    }

    static void AssertIndexedMeshLoads(string mesh)
    {
        Assert.IsTrue(
            NpcPrefabIndex.TryGetResourcesPath(mesh, out string resourcesPath),
            "index must map exact npcgrp spelling for " + mesh);
        GameObject prefab = NpcPrefabResources.LoadGameObject(resourcesPath);
        Assert.IsNotNull(prefab, "Resources prefab must load for " + mesh + " at " + resourcesPath);
        Assert.IsTrue(NpcPrefabResources.LooksLikeNpcPrefab(prefab));
    }

    [Test]
    public void TryGetResourcesPath_rejects_null_or_empty()
    {
        Assert.IsFalse(NpcPrefabIndex.TryGetResourcesPath(null, out _));
        Assert.IsFalse(NpcPrefabIndex.TryGetResourcesPath("", out _));
    }

    [Test]
    public void Npc_prefab_load_path_does_not_call_Resources_LoadAll()
    {
        string cacheHelpers = File.ReadAllText(
            Path.Combine(Application.dataPath, "Scripts/Database/Model/Abstract/AbstractCache.Helpers.cs"));
        string npcResources = File.ReadAllText(
            Path.Combine(Application.dataPath, "Scripts/Database/NpcPrefabResources.cs"));
        Assert.IsFalse(cacheHelpers.Contains("Resources.LoadAll<GameObject>"));
        Assert.IsFalse(npcResources.Contains("LoadAll"));
    }

    [Test]
    public void World_startup_chunk_builds_catalog_without_prefab_preload()
    {
        string phases = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/Game/Manager/TableInitializer.Phases.cs"));
        Assert.IsFalse(phases.Contains("models.CacheDeferredEtcItems"));
        Assert.IsFalse(phases.Contains("models.CacheDeferredNpcs"));
        StringAssert.Contains(LoginStartupChunkIds.ModelsBuildNpcMaterialCatalog, phases);
        StringAssert.Contains("models.BuildNpcMaterialCatalog", phases);
    }
}