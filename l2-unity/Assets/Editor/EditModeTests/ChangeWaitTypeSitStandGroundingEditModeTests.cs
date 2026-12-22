using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Sit/stand <c>ChangeWaitType</c> must keep the user pawn on the walk mesh (shared PlaceUserPawn) and must not
/// jump to a bogus server sit Z that would leave the hero floating until locomotion re-grounds.
/// </summary>
public sealed class ChangeWaitTypeSitStandGroundingEditModeTests
{
    GameObject _floor;
    GameObject _pawn;
    PlayerEntity _hero;
    UserEntity _remote;

    [TearDown]
    public void TearDown()
    {
        if (_floor != null)
            Object.DestroyImmediate(_floor);
        if (_pawn != null)
            Object.DestroyImmediate(_pawn);
        PawnFeetProfile.ResetForTests();
    }

    [Test]
    public void ReplicateGroundedServerPosition_for_sit_stand_keeps_grounded_Y_not_wire_sit_Z()
    {
        Vector3 grounded = new Vector3(3f, 10.12f, 4f);
        Vector3 elevatedPacket = new Vector3(3f, 12.4f, 4f);

        Vector3 replicated = InterludeChangeWaitTypeApply.ReplicateGroundedServerPosition(
            elevatedPacket, grounded, WaitType.WT_SITTING);

        Assert.AreEqual(10.12f, replicated.y, 1e-4f);
        Assert.AreEqual(elevatedPacket.x, replicated.x, 1e-4f);
        Assert.AreEqual(elevatedPacket.z, replicated.z, 1e-4f);

        Vector3 fakeDeath = InterludeChangeWaitTypeApply.ReplicateGroundedServerPosition(
            elevatedPacket, grounded, WaitType.WT_START_FAKEDEATH);
        Assert.AreEqual(elevatedPacket, fakeDeath);
    }

    [Test]
    public void ResolveUserPlacementReference_for_sit_stand_keeps_current_root_height_not_wire_sit_Z()
    {
        var hero = new GameObject("hero");
        var entity = hero.AddComponent<PlayerEntity>();
        Vector3 current = new Vector3(3f, 10.12f, 4f);
        hero.transform.position = current;
        Vector3 elevatedPacket = new Vector3(3f, 12.4f, 4f);

        Vector3 reference = InterludeChangeWaitTypeApply.ResolveUserPlacementReference(
            entity, WaitType.WT_SITTING, elevatedPacket, current);

        Assert.AreEqual(current, reference, "sit/stand must stay on the current rooted deck, not the wire vector");

        Vector3 fakeDeath = InterludeChangeWaitTypeApply.ResolveUserPlacementReference(
            entity, WaitType.WT_START_FAKEDEATH, elevatedPacket, current);
        Assert.AreEqual(elevatedPacket, fakeDeath, "non-posture wait types keep the full wire position");
    }

    [Test]
    public void SettlePosition_sit_does_not_raise_the_local_hero_when_server_Z_is_elevated()
    {
        _floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        _floor.name = "walk_floor";
        _floor.transform.position = new Vector3(0f, 9.5f, 0f);
        _floor.transform.localScale = new Vector3(20f, 1f, 20f);
        Physics.SyncTransforms();

        _pawn = new GameObject("hero");
        _pawn.AddComponent<CharacterController>();
        _hero = _pawn.AddComponent<PlayerEntity>();
        _hero.RaceId = CharacterRaceAnimation.MOrc;
        _hero.Identity = new EntityIdentity { Id = 9902493, Name = "OrcFighter" };

        Vector3 groundedRoot = new Vector3(1f, 10f, 2f);
        Assert.IsTrue(EntitySpawnShared.PlaceUserPawnAtServer(
            _pawn, _hero.Identity, _hero.RaceId, new Vector3(1f, 10.7f, 2f), Quaternion.identity));
        Assert.AreEqual(10f, _pawn.transform.position.y, 1e-3f);

        float rootBefore = _pawn.transform.position.y;
        Vector3 l2 = VectorUtils.ConvertPosUnityToL2j(groundedRoot);
        l2.z += 200f;
        var dto = ChangeWaitTypeDto.FromNet(
            _hero.Identity.Id,
            (int)WaitType.WT_SITTING,
            Mathf.RoundToInt(l2.x),
            Mathf.RoundToInt(l2.y),
            Mathf.RoundToInt(l2.z));

        InterludeChangeWaitTypeApply.SettlePosition(_hero, dto);

        Assert.AreEqual(rootBefore, _pawn.transform.position.y, 1e-3f, "sit must not float up with server Z");
        Assert.AreEqual(groundedRoot.x, _pawn.transform.position.x, 1e-3f);
        Assert.AreEqual(groundedRoot.z, _pawn.transform.position.z, 1e-3f);
        Assert.AreEqual(rootBefore, _hero.Identity.ServerPosition.y, 1e-3f,
            "replicated server root must not keep the sit collision Z offset");
    }

    [Test]
    public void SettlePosition_sit_regrounds_remote_on_walk_mesh_instead_of_snap_skip()
    {
        _floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        _floor.name = "walk_floor";
        _floor.transform.position = new Vector3(0f, 4.5f, 0f);
        _floor.transform.localScale = new Vector3(20f, 1f, 20f);
        Physics.SyncTransforms();

        _pawn = new GameObject("remote");
        _pawn.AddComponent<CharacterController>();
        _remote = _pawn.AddComponent<UserEntity>();
        _remote.RaceId = CharacterRaceAnimation.MDarkElf;
        _remote.Identity = new EntityIdentity { Id = 9902494, Name = "Remote" };

        Assert.IsTrue(EntitySpawnShared.PlaceUserPawnAtServer(
            _pawn, _remote.Identity, _remote.RaceId, new Vector3(0f, 5.2f, 0f), Quaternion.identity));
        Assert.AreEqual(5f, _pawn.transform.position.y, 1e-3f);

        float rootBefore = _pawn.transform.position.y;
        Vector3 l2 = VectorUtils.ConvertPosUnityToL2j(_pawn.transform.position);
        l2.z += 180f;
        var dto = ChangeWaitTypeDto.FromNet(
            _remote.Identity.Id,
            (int)WaitType.WT_SITTING,
            Mathf.RoundToInt(l2.x),
            Mathf.RoundToInt(l2.y),
            Mathf.RoundToInt(l2.z));

        InterludeChangeWaitTypeApply.SettlePosition(_remote, dto);

        Assert.AreEqual(rootBefore, _pawn.transform.position.y, 1e-3f);
    }

    [Test]
    public void SettlePosition_failed_ground_leaves_transform_and_server_unchanged()
    {
        _floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        _floor.name = "walk_floor";
        _floor.transform.position = new Vector3(0f, 9.5f, 0f);
        _floor.transform.localScale = new Vector3(20f, 1f, 20f);
        Physics.SyncTransforms();

        _pawn = new GameObject("hero");
        _pawn.AddComponent<CharacterController>();
        _hero = _pawn.AddComponent<PlayerEntity>();
        _hero.RaceId = CharacterRaceAnimation.MOrc;
        _hero.Identity = new EntityIdentity { Id = 9902495, Name = "OrcFighter" };

        Assert.IsTrue(EntitySpawnShared.PlaceUserPawnAtServer(
            _pawn, _hero.Identity, _hero.RaceId, new Vector3(2f, 10.6f, 3f), Quaternion.identity));

        Vector3 rootBefore = _pawn.transform.position;
        Vector3 serverBefore = _hero.Identity.ServerPosition;
        Vector3 awayUnity = new Vector3(5000f, 5000f, 5000f);
        Vector3 awayL2 = VectorUtils.ConvertPosUnityToL2j(awayUnity);

        var dto = ChangeWaitTypeDto.FromNet(
            _hero.Identity.Id,
            (int)WaitType.WT_START_FAKEDEATH,
            Mathf.RoundToInt(awayL2.x),
            Mathf.RoundToInt(awayL2.y),
            Mathf.RoundToInt(awayL2.z));

        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("no walkable ground"));
        InterludeChangeWaitTypeApply.SettlePosition(_hero, dto);

        Assert.Less(Vector3.Distance(rootBefore, _pawn.transform.position), 1e-4f, "transform must roll back when snap fails");
        Assert.AreEqual(serverBefore.x, _hero.Identity.ServerPosition.x, 1e-4f);
        Assert.AreEqual(serverBefore.y, _hero.Identity.ServerPosition.y, 1e-4f);
        Assert.AreEqual(serverBefore.z, _hero.Identity.ServerPosition.z, 1e-4f);
        Assert.Less(Vector3.Distance(rootBefore, _hero.Identity.Position), 1e-4f, "replicated root must stay pre-packet");
    }

    [Test]
    public void SettlePosition_in_place_sit_stand_preserves_grounded_hero_capsule_skin_offset()
    {
        _floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        _floor.name = "walk_floor";
        _floor.transform.position = new Vector3(0f, 9.5f, 0f);
        _floor.transform.localScale = new Vector3(20f, 1f, 20f);
        Physics.SyncTransforms();

        _pawn = new GameObject("hero");
        _pawn.AddComponent<CharacterController>();
        _hero = _pawn.AddComponent<PlayerEntity>();
        _hero.RaceId = CharacterRaceAnimation.MOrc;
        _hero.Identity = new EntityIdentity { Id = 9902496, Name = "OrcFighter" };

        // CharacterController on player prefabs rests ~5 mm above the walk mesh (capsuleBottom = -0.005).
        Vector3 controllerRest = new Vector3(1f, 10.005f, 2f);
        _pawn.transform.position = controllerRest;
        _hero.Identity.Position = controllerRest;
        _hero.Identity.SetServerPosition(controllerRest);

        Vector3 elevatedL2 = VectorUtils.ConvertPosUnityToL2j(controllerRest);
        elevatedL2.z += 200f;
        var standDto = ChangeWaitTypeDto.FromNet(
            _hero.Identity.Id,
            (int)WaitType.WT_STANDING,
            Mathf.RoundToInt(elevatedL2.x),
            Mathf.RoundToInt(elevatedL2.y),
            Mathf.RoundToInt(elevatedL2.z));

        InterludeChangeWaitTypeApply.SettlePosition(_hero, standDto);

        Assert.AreEqual(controllerRest.y, _pawn.transform.position.y, 1e-4f,
            "in-place sit/stand must keep the CharacterController resting height instead of pushing 5 mm into the floor");
        Assert.AreEqual(controllerRest.y, _hero.Identity.ServerPosition.y, 1e-4f,
            "replicated server Y must match the preserved grounded root");

        Assert.IsFalse(
            InterludeChangeWaitTypeApply.ShouldPreserveGroundedControllerPose(
                _hero, WaitType.WT_STANDING, new Vector3(1f, 10.5f, 2f), new Vector3(1f, 10f, 2f)),
            "an elevated hero (> 2 cm off the deck) must still be snapped back onto the floor");
    }
}