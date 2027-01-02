using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>#3180 PR A: user pawn server-authority grounding (position correction, stop, spawn).</summary>
public sealed class PlayerGrounding3180EditModeTests
{
    readonly System.Collections.Generic.List<GameObject> _created =
        new System.Collections.Generic.List<GameObject>();

    [TearDown]
    public void TearDown()
    {
        PawnFeetProfile.ResetForTests();
        for (int i = _created.Count - 1; i >= 0; i--)
        {
            if (_created[i] != null)
                Object.DestroyImmediate(_created[i]);
        }

        _created.Clear();
    }

    GameObject Track(GameObject go)
    {
        if (go != null)
            _created.Add(go);
        return go;
    }

    static GameObject WalkSlab(string name, Vector3 center, Vector3 scale)
    {
        int layer = LayerMask.NameToLayer("Terrain");
        if (layer < 0)
            layer = 0;
        GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
        slab.name = name;
        slab.layer = layer;
        slab.transform.position = center;
        slab.transform.localScale = scale;
        return slab;
    }

    static PlayerEntity NewLocalHero(float rootY, int id = 318_000_001)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "local-hero";
        go.AddComponent<CharacterController>();
        var player = go.AddComponent<PlayerEntity>();
        player.RaceId = CharacterRaceAnimation.MOrc;
        player.Identity = new EntityIdentity
        {
            Id = id,
            Name = "Hero3180",
            PlayerClass = (int)ClassId.ORC_FIGHTER,
        };
        go.transform.position = new Vector3(1f, rootY, 2f);
        return player;
    }

    static UserEntity NewRemoteUser(float rootY, int id = 318_000_002)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "remote-user";
        go.AddComponent<CharacterController>();
        var user = go.AddComponent<UserEntity>();
        user.RaceId = CharacterRaceAnimation.MDarkElf;
        user.Identity = new EntityIdentity { Id = id, Name = "Remote3180" };
        go.transform.position = new Vector3(0f, rootY, 0f);
        return user;
    }

    [Test]
    public void Authority_snap_server_height_two_meters_below_only_floor_puts_player_on_floor()
    {
        Track(WalkSlab("deck", new Vector3(0f, 9.5f, 0f), new Vector3(20f, 1f, 20f)));
        Physics.SyncTransforms();
        float deckTop = 10f;
        PlayerEntity hero = NewLocalHero(deckTop);
        Track(hero.gameObject);

        const float wireX = 3.141f;
        const float wireZ = -2.718f;
        Vector3 wire = new Vector3(wireX, deckTop - 2f, wireZ);
        PawnGroundingAuthority.ApplyAuthorityGroundedPose(hero, wire, Quaternion.identity);

        Assert.AreEqual(deckTop, hero.transform.position.y, 1e-3f);
        Assert.AreEqual(wireX, hero.transform.position.x, 1e-6f);
        Assert.AreEqual(wireZ, hero.transform.position.z, 1e-6f);
        Assert.AreEqual(deckTop, hero.Identity.ServerPosition.y, 1e-3f);
    }

    [Test]
    public void Authority_snap_two_levels_server_reports_lower_deck_puts_player_on_lower()
    {
        Track(WalkSlab("lower", new Vector3(0f, 4.5f, 0f), new Vector3(20f, 1f, 20f)));
        Track(WalkSlab("upper", new Vector3(0f, 14.5f, 0f), new Vector3(12f, 1f, 12f)));
        Physics.SyncTransforms();

        PlayerEntity hero = NewLocalHero(15f);
        Track(hero.gameObject);
        hero.Identity.NoteLastValidGroundY(15f);

        Vector3 wireLower = new Vector3(1f, 5f, 2f);
        PawnGroundingAuthority.ApplyAuthorityGroundedPose(hero, wireLower, Quaternion.identity);

        Assert.AreEqual(5f, hero.transform.position.y, 1e-3f);
        Assert.AreEqual(1f, hero.transform.position.x, 1e-6f);
        Assert.AreEqual(2f, hero.transform.position.z, 1e-6f);
    }

    [Test]
    public void Authority_snap_server_height_matches_neither_floor_uses_last_valid_ground_y()
    {
        Track(WalkSlab("lower", new Vector3(0f, 4.5f, 0f), new Vector3(20f, 1f, 20f)));
        Track(WalkSlab("upper", new Vector3(0f, 14.5f, 0f), new Vector3(12f, 1f, 12f)));
        Physics.SyncTransforms();

        const float upperY = 15f;
        PlayerEntity hero = NewLocalHero(upperY);
        Track(hero.gameObject);
        hero.Identity.NoteLastValidGroundY(upperY);

        Vector3 wireBetween = new Vector3(1f, 12f, 2f);
        PawnGroundingAuthority.ApplyAuthorityGroundedPose(hero, wireBetween, Quaternion.identity);

        Assert.AreEqual(upperY, hero.transform.position.y, 1e-3f);
        Assert.AreEqual(upperY, hero.Identity.ServerPosition.y, 1e-3f);
    }

    [Test]
    public void Teleport_clear_last_valid_ground_y_old_high_deck_does_not_affect_lower_place()
    {
        Track(WalkSlab("high", new Vector3(0f, 24.5f, 0f), new Vector3(20f, 1f, 20f)));
        Track(WalkSlab("low", new Vector3(0f, 4.5f, 0f), new Vector3(20f, 1f, 20f)));
        Physics.SyncTransforms();

        PlayerEntity hero = NewLocalHero(25f);
        Track(hero.gameObject);
        hero.Identity.NoteLastValidGroundY(25f);

        hero.transform.position = new Vector3(5f, 5f, 5f);
        hero.Identity.ClearLastValidGroundY();
        Vector3 wireLow = new Vector3(5f, 5.2f, 5f);
        PawnGroundingAuthority.ApplyAuthorityGroundedPose(hero, wireLow, Quaternion.identity);

        Assert.AreEqual(5f, hero.transform.position.y, 1e-3f,
            "cleared last valid must not pull the pawn back to the previous high deck");
    }

    [UnityTest]
    public IEnumerator No_floor_loaded_holds_height_then_places_when_mesh_arrives()
    {
        PlayerEntity hero = NewLocalHero(17f);
        Track(hero.gameObject);
        Vector3 wire = new Vector3(2f, 17f, 3f);

        PawnGroundingAuthority.GroundResolveResult held =
            PawnGroundingAuthority.ResolveWalkRoot(
                hero.Identity,
                wire,
                hero.transform.position.y,
                hero,
                null,
                PawnGroundingAuthority.GroundingWirePolicy.ServerHeightWins);
        Assert.AreEqual(17f, held.Root.y, 1e-3f, "no mesh yet: hold current height");

        Track(WalkSlab("late", new Vector3(0f, 9.5f, 0f), new Vector3(20f, 1f, 20f)));
        Physics.SyncTransforms();
        yield return null;

        Assert.IsTrue(EntitySpawnShared.PlaceUserPawnAtServer(
            hero.gameObject, hero.Identity, hero.RaceId, wire, Quaternion.identity));
        Assert.AreEqual(10f, hero.transform.position.y, 1e-3f);
    }

    [Test]
    public void Stop_correct_position_grounds_wrong_height_for_local_and_remote_user()
    {
        Track(WalkSlab("deck", new Vector3(0f, 9.5f, 0f), new Vector3(20f, 1f, 20f)));
        Physics.SyncTransforms();
        float deckTop = 10f;

        PlayerEntity hero = NewLocalHero(deckTop);
        Track(hero.gameObject);
        UserEntity remote = NewRemoteUser(deckTop);
        Track(remote.gameObject);

        Vector3 badStop = new Vector3(0.5f, deckTop - 1.5f, 1.5f);
        StopMoveDto dto = StopMoveDto.FromUnity(hero.Identity.Id, badStop, 0);

        EntityActionStop.TryCorrectPosition(hero, dto, null, skipCorrection: false);
        Assert.AreEqual(deckTop, hero.transform.position.y, 1e-3f);
        Assert.AreEqual(0.5f, hero.transform.position.x, 1e-6f);

        StopMoveDto remoteDto = StopMoveDto.FromUnity(remote.Identity.Id, badStop, 0);
        EntityActionStop.TryCorrectPosition(remote, remoteDto, null, skipCorrection: false);
        Assert.AreEqual(deckTop, remote.transform.position.y, 1e-3f);
        Assert.AreEqual(0.5f, remote.transform.position.x, 1e-6f);
    }

    [Test]
    public void Swimming_and_flying_authority_snap_leave_wire_position_unchanged()
    {
        Track(WalkSlab("deck", new Vector3(0f, 9.5f, 0f), new Vector3(20f, 1f, 20f)));
        Physics.SyncTransforms();

        PlayerEntity swimmer = NewLocalHero(10f);
        Track(swimmer.gameObject);
        swimmer.Identity.InsideZone = 1;
        Vector3 swimWire = new Vector3(1f, 4f, 2f);
        PawnGroundingAuthority.ApplyAuthorityGroundedPose(swimmer, swimWire, Quaternion.identity);
        Assert.AreEqual(swimWire, swimmer.transform.position);

        PlayerEntity flier = NewLocalHero(10f);
        Track(flier.gameObject);
        flier.BodyType = EntityBodyType.Flying;
        flier.Identity.ServerReportsFlying = true;
        Vector3 flyWire = new Vector3(2f, 18f, 3f);
        PawnGroundingAuthority.ApplyAuthorityGroundedPose(flier, flyWire, Quaternion.identity);
        Assert.AreEqual(flyWire, flier.transform.position);
    }
}