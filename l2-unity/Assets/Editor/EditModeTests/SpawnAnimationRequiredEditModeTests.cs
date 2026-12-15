using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2226 5b: a spawned pawn without a NetworkAnimationController can't register for animation or skill casts, so the
/// spawners throw naming the pawn and the prefab instead of skipping the registration silently. All 341 NPC/monster
/// prefabs of the imported packages and all race prefabs carry the component (scanned when this was written).
/// </summary>
public sealed class SpawnAnimationRequiredEditModeTests
{
    GameObject _go;

    [TearDown]
    public void TearDown()
    {
        if (_go != null)
            Object.DestroyImmediate(_go);
    }

    [Test]
    public void A_prefab_without_NetworkAnimationController_throws_naming_the_pawn_and_the_prefab()
    {
        _go = new GameObject("Orc_m001");

        var e = Assert.Throws<System.InvalidOperationException>(() =>
            EntitySpawnShared.RequireAnimation<NetworkAnimationController>("NpcSpawner", "npcId=20001 class=Orc mesh=LineageMonsters.orc_m001", _go));

        StringAssert.Contains("[NpcSpawner]", e.Message);
        StringAssert.Contains("npcId=20001 class=Orc mesh=LineageMonsters.orc_m001", e.Message);
        StringAssert.Contains("prefab 'Orc_m001'", e.Message);
        StringAssert.Contains("NetworkAnimationController", e.Message);
    }
}
