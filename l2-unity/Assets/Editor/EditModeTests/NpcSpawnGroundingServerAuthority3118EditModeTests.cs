using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class NpcSpawnGroundingServerAuthority3118EditModeTests
{
    GameObject _floor;
    GameObject _pawn;

    [TearDown]
    public void TearDown()
    {
        if (_floor != null)
            Object.DestroyImmediate(_floor);
        if (_pawn != null)
            Object.DestroyImmediate(_pawn);
    }

    [Test]
    public void Spawn_resnap_replicates_grounded_Y_into_server_authority()
    {
        int layer = LayerMask.NameToLayer("Terrain");
        if (layer < 0)
            layer = 0;
        _floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        _floor.layer = layer;
        _floor.transform.position = new Vector3(0f, 9.5f, 0f);
        _floor.transform.localScale = new Vector3(20f, 1f, 20f);
        Physics.SyncTransforms();

        _pawn = new GameObject("npc");
        var identity = new EntityIdentity
        {
            Id = 880_311_801,
            NpcId = 20001,
            EntityType = EntityType.Monster,
            Name = "Gremlin"
        };
        identity.SetServerPosition(new Vector3(0f, 4f, 0f));
        _pawn.transform.position = new Vector3(0f, 4f, 0f);
        _pawn.AddComponent<MonsterEntity>().Identity = identity;

        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
            @"\[PawnGrounding\] wire Y diverged from walk mesh \(>4\.2 m\) objectId=880311801"));
        EntitySpawnShared.ReapplyGroundAfterActivate(_pawn, identity);

        Assert.AreEqual(10f, _pawn.transform.position.y, 1e-3f);
        Assert.AreEqual(10f, identity.ServerPosition.y, 1e-3f);
    }
}