using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public sealed class MountRideVisual3617EditModeTests
{
    readonly List<GameObject> _created = new List<GameObject>();
    StriderRideService _ride;

    [SetUp]
    public void SetUp()
    {
        _ride = new StriderRideService();
        InterludeMountablePetCatalog.EnsureLoaded();
    }

    [TearDown]
    public void TearDown()
    {
        ActionAvailabilityPacketServices.Availability.NoteClientMountedVisual(false);
        for (int i = _created.Count - 1; i >= 0; i--)
        {
            if (_created[i] != null)
                Object.DestroyImmediate(_created[i]);
        }

        _created.Clear();
        _ride = null;
    }

    [Test]
    public void Wyvern_mount_sets_flying_inside_zone_and_dismount_restores()
    {
        PlayerEntity rider = CreateRider(361_700_001);
        byte beforeZone = 7;
        rider.Identity.InsideZone = beforeZone;

        Assert.IsTrue(_ride.TryMount(rider, InterludeMountKind.Wyvern));
        Assert.IsTrue(_ride.IsWyvernRiding(rider));
        Assert.AreEqual(InterludeMountKind.Wyvern, _ride.GetMountKind(rider));
        Assert.AreEqual((byte)2, rider.Identity.InsideZone);

        _ride.Dismount(rider);
        Assert.IsFalse(_ride.IsRiding(rider));
        Assert.AreEqual(beforeZone, rider.Identity.InsideZone);
    }

    [Test]
    public void Strider_mount_does_not_force_flying_inside_zone()
    {
        PlayerEntity rider = CreateRider(361_700_002);
        rider.Identity.InsideZone = 0;

        Assert.IsTrue(_ride.TryMount(rider, InterludeMountKind.Strider));
        Assert.IsTrue(_ride.IsRiding(rider));
        Assert.IsFalse(_ride.IsWyvernRiding(rider));
        Assert.AreEqual((byte)0, rider.Identity.InsideZone);

        _ride.Dismount(rider);
    }

    [Test]
    public void Switching_mount_kind_replaces_visual_seat()
    {
        PlayerEntity rider = CreateRider(361_700_003);
        Assert.IsTrue(_ride.TryMount(rider, InterludeMountKind.Strider));
        GameObject firstMount = FindChildNamed(rider.transform, "strider_ride");
        Assert.IsNotNull(firstMount);

        Assert.IsTrue(_ride.TryMount(rider, InterludeMountKind.Wyvern));
        Assert.IsTrue(_ride.IsWyvernRiding(rider));
        GameObject wyvernMount = FindChildNamed(rider.transform, "wyvern_ride");
        Assert.IsNotNull(wyvernMount);
        Assert.IsTrue(firstMount == null || !firstMount.activeInHierarchy);

        _ride.Dismount(rider);
    }

    [Test]
    public void Wyvern_flight_exempts_walk_ground_clamp_via_inside_zone()
    {
        PlayerEntity rider = CreateRider(361_700_004);
        _ride.TryMount(rider, InterludeMountKind.Wyvern);
        Assert.IsTrue(PawnGroundingAuthority.ExemptFromWalkGroundClamp(rider));
        Vector3 wire = new Vector3(10f, 500f, 12f);
        PawnGroundingAuthority.GroundResolveResult resolved =
            PawnGroundingAuthority.ResolveWalkRoot(rider.Identity, wire, 0f, rider);
        Assert.AreEqual(500f, resolved.Root.y, 1e-3f);
        _ride.Dismount(rider);
    }

    [Test]
    public void Forget_rider_cleans_seat_on_despawn()
    {
        PlayerEntity rider = CreateRider(361_700_005);
        Assert.IsTrue(_ride.TryMount(rider, InterludeMountKind.Strider));
        _ride.ForgetRider(rider.Identity.Id);
        Assert.IsFalse(_ride.IsRiding(rider));
    }

    [Test]
    public void Vertical_blend_approach_sets_climb_velocity_toward_target()
    {
        Vector3 from = new Vector3(0f, 10f, 0f);
        Vector3 to = new Vector3(0f, 20f, 0f);
        Vector3 velocity = PlayerWyvernFlightMovement.PlanarVelocityToward(from, to, 5f);
        velocity = PlayerWyvernFlightMovement.BlendVerticalApproach(velocity, from, to, 5f, 0.5f);
        Assert.Greater(velocity.y, 0f);
    }

    PlayerEntity CreateRider(int id)
    {
        GameObject go = new GameObject("rider-" + id);
        _created.Add(go);
        var rider = go.AddComponent<PlayerEntity>();
        rider.RaceId = CharacterRaceAnimation.MFighter;
        rider.Identity = new EntityIdentity { Id = id, Name = "Rider" };
        return rider;
    }

    static GameObject FindChildNamed(Transform root, string name)
    {
        if (root == null)
            return null;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name == name)
                return child.gameObject;
        }

        return null;
    }
}