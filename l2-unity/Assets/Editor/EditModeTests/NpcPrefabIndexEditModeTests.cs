using System.IO;
using System.Reflection;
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
    public void LoadNpc_does_not_call_Resources_LoadAll()
    {
        string indexPath = Path.Combine(Application.streamingAssetsPath, NpcPrefabIndex.RelativePath);
        Assume.That(File.Exists(indexPath));
        string src = File.ReadAllText("Assets/Scripts/Database/Model/Abstract/AbstractCache.Helpers.cs");
        Assert.IsFalse(src.Contains("Resources.LoadAll<GameObject>"));
    }

    [Test]
    public void MarkWorldReady_world_chunks_do_not_preload_all_npc_prefabs()
    {
        string phases = File.ReadAllText("Assets/Scripts/Game/Manager/TableInitializer.Phases.cs");
        Assert.IsFalse(phases.Contains("models.CacheDeferredEtcItems"));
        StringAssert.Contains(LoginStartupChunkIds.ModelsBuildNpcMaterialCatalog, phases);
    }
}