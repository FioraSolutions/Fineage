using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Local hero spawn uses the shared user placement path (PlaceUserPawn), and tile-ready resnap re-grounds an idle hero.
/// </summary>
public sealed class UserPawnSpawnPlacementEditModeTests
{
    GameObject _floor;
    GameObject _pawn;
    GameObject _worldHost;

    [TearDown]
    public void TearDown()
    {
        if (_floor != null)
            Object.DestroyImmediate(_floor);
        if (_pawn != null)
            Object.DestroyImmediate(_pawn);
        if (_worldHost != null)
            Object.DestroyImmediate(_worldHost);
        PawnFeetProfile.ResetForTests();
    }

    [Test]
    public void PlaceUserPawnForSpawn_lifts_local_hero_when_capsule_clipped_below_walk_mesh()
    {
        _floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        _floor.name = "walk_floor";
        _floor.transform.position = new Vector3(0f, 9.5f, 0f);
        _floor.transform.localScale = new Vector3(20f, 1f, 20f);
        Physics.SyncTransforms();

        _pawn = new GameObject("hero");
        _pawn.AddComponent<CharacterController>();
        var identity = new EntityIdentity { Id = 990001, Name = "Hero", PlayerClass = (int)ClassId.ORC_FIGHTER };
        var appearance = new PlayerAppearance { Sex = 0 };
        PlayerPawnCollisionApply.Ensure(appearance, identity.PlayerClass, appearance.Sex);
        _pawn.AddComponent<CharacterController>();

        // Server height lands the retail capsule partly under the walk mesh (knee-deep before move).
        Vector3 server = new Vector3(1f, 9.65f, 2f);

        Assert.IsTrue(EntitySpawnShared.PlaceUserPawnForSpawn(
            _pawn,
            identity,
            CharacterRaceAnimation.MOrc,
            appearance,
            identity.PlayerClass,
            appearance.Sex,
            server,
            Quaternion.identity,
            localSimulatedCharacterController: true));

        Assert.AreEqual(10f, _pawn.transform.position.y, 1e-3f, "feet root on walk top after CC settle");
        CharacterController cc = _pawn.GetComponent<CharacterController>();
        Assert.IsNotNull(cc);
        Assert.IsTrue(cc.enabled);
        Assert.Greater(cc.height, 0.5f);
    }

    [Test]
    public void ReapplyUserGround_raises_local_player_after_walk_mesh_arrives()
    {
        _pawn = new GameObject("hero");
        var player = _pawn.AddComponent<PlayerEntity>();
        var identity = new EntityIdentity { Id = 990003, Name = "Hero", PlayerClass = (int)ClassId.ORC_FIGHTER };
        var appearance = new PlayerAppearance { Sex = 0 };
        player.Identity = identity;
        player.RaceId = CharacterRaceAnimation.MOrc;

        Vector3 server = new Vector3(0f, 9.6f, 0f);
        Assert.IsFalse(EntitySpawnShared.PlaceUserPawnForSpawn(
            _pawn, identity, player.RaceId, appearance, identity.PlayerClass, appearance.Sex,
            server, Quaternion.identity, localSimulatedCharacterController: true));
        Assert.AreEqual(9.6f, _pawn.transform.position.y, 1e-3f);

        _floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        _floor.transform.position = new Vector3(0f, 9.5f, 0f);
        _floor.transform.localScale = new Vector3(20f, 1f, 20f);
        Physics.SyncTransforms();

        EntitySpawnShared.ReapplyUserGround(player, false);
        Assert.AreEqual(10f, _pawn.transform.position.y, 1e-3f);
    }

    [Test]
    public void PlaceUserPawnForSpawn_on_inactive_pawn_without_ground_does_not_fail_coroutine_host()
    {
        _worldHost = new GameObject("world-host");
        var world = _worldHost.AddComponent<World>();
        WorldApplyPacketServices.Bind(gameWorld: world);

        _pawn = new GameObject("hero");
        _pawn.SetActive(false);
        _pawn.AddComponent<UserEntity>();

        var identity = new EntityIdentity { Id = 990004, Name = "Hero", PlayerClass = (int)ClassId.ORC_FIGHTER };
        var appearance = new PlayerAppearance { Sex = 0 };
        Vector3 nowhere = new Vector3(8000f, 8000f, 8000f);

        Assert.DoesNotThrow(() =>
        {
            Assert.IsFalse(EntitySpawnShared.PlaceUserPawnForSpawn(
                _pawn,
                identity,
                CharacterRaceAnimation.MOrc,
                appearance,
                identity.PlayerClass,
                appearance.Sex,
                nowhere,
                Quaternion.identity,
                localSimulatedCharacterController: false));
        });

        LogAssert.NoUnexpectedReceived();
        EntitySpawnShared.ForgetUserGround(identity.Id);
    }

    [Test]
    public void ReapplyUserGround_regrounds_idle_local_player_onto_bsp_deck_that_joined_after_terrain()
    {
        // Tile load order: terrain collider first, BSP walkway (a few cm above terrain) joins later.
        _floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        _floor.name = "terrain";
        _floor.transform.position = new Vector3(0f, 9.47f, 0f);
        _floor.transform.localScale = new Vector3(20f, 1f, 20f); // top at 9.97
        Physics.SyncTransforms();

        _pawn = new GameObject("hero");
        var player = _pawn.AddComponent<PlayerEntity>();
        var identity = new EntityIdentity { Id = 990005, Name = "Hero", PlayerClass = (int)ClassId.ORC_FIGHTER };
        var appearance = new PlayerAppearance { Sex = 0 };
        player.Identity = identity;
        player.RaceId = CharacterRaceAnimation.MOrc;

        Assert.IsTrue(EntitySpawnShared.PlaceUserPawnForSpawn(
            _pawn, identity, player.RaceId, appearance, identity.PlayerClass, appearance.Sex,
            new Vector3(0f, 9.97f, 0f), Quaternion.identity, localSimulatedCharacterController: true));
        Assert.AreEqual(9.97f, _pawn.transform.position.y, 1e-3f, "spawn lands on the terrain present at that moment");

        _worldHost = GameObject.CreatePrimitive(PrimitiveType.Cube);
        _worldHost.name = "bsp_walkway";
        _worldHost.transform.position = new Vector3(0f, 9.5f, 0f);
        _worldHost.transform.localScale = new Vector3(20f, 1f, 20f); // top at 10.0
        Physics.SyncTransforms();

        EntitySpawnShared.ReapplyUserGround(player, true);
        Assert.AreEqual(10f, _pawn.transform.position.y, 1e-3f, "idle hero moves onto the BSP deck after the tile is complete");
        Assert.AreEqual(10f, identity.Position.y, 1e-3f);
        EntitySpawnShared.ForgetUserGround(identity.Id);
    }

    [Test]
    public void ReapplyUserGround_leaves_moving_local_player_alone()
    {
        _floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        _floor.transform.position = new Vector3(0f, 9.47f, 0f);
        _floor.transform.localScale = new Vector3(20f, 1f, 20f);
        Physics.SyncTransforms();

        _pawn = new GameObject("hero");
        var player = _pawn.AddComponent<PlayerEntity>();
        var identity = new EntityIdentity { Id = 990006, Name = "Hero", PlayerClass = (int)ClassId.ORC_FIGHTER };
        var appearance = new PlayerAppearance { Sex = 0 };
        player.Identity = identity;
        player.RaceId = CharacterRaceAnimation.MOrc;
        Assert.IsTrue(EntitySpawnShared.PlaceUserPawnForSpawn(
            _pawn, identity, player.RaceId, appearance, identity.PlayerClass, appearance.Sex,
            new Vector3(0f, 9.97f, 0f), Quaternion.identity, localSimulatedCharacterController: true));

        var controller = _pawn.AddComponent<PlayerController>();
        controller.MoveToPoint(new MovementTarget(new Vector3(5f, 9.97f, 0f), 0.1f, true));
        Assert.IsTrue(controller.RunningToDestination);

        _worldHost = GameObject.CreatePrimitive(PrimitiveType.Cube);
        _worldHost.transform.position = new Vector3(0f, 9.5f, 0f);
        _worldHost.transform.localScale = new Vector3(20f, 1f, 20f);
        Physics.SyncTransforms();

        EntitySpawnShared.ReapplyUserGround(player, true);
        Assert.AreEqual(9.97f, _pawn.transform.position.y, 1e-3f, "a moving hero is not teleported by tile resnap");
        EntitySpawnShared.ForgetUserGround(identity.Id);
    }
}