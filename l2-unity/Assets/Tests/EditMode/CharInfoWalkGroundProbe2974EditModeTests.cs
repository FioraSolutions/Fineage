using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2974 / #3066 — CharInfo walk ground probes rest on deck until locomotion,
/// server teleport, local XZ move, or ungrounded feet.
/// </summary>
public sealed class CharInfoWalkGroundProbe2974EditModeTests
{
    static Vector3 ServerUnity(float xUu, float yUu, float zUu) =>
        VectorUtils.ConvertPosToUnity(new Vector3(xUu, yUu, zUu));

    [Test]
    public void Resting_skips_redundant_probes_when_server_and_feet_unchanged()
    {
        var probe = new CharInfoWalkGroundProbe();
        Vector3 feet = ServerUnity(100f, -3000f, 200f);
        Vector3 auth = feet;

        Assert.IsTrue(probe.ShouldProbeFloor(locomotionActive: false, feet, auth, feetAlignedWithWalkMesh: true));
        probe.MarkAtRestOnFloor(feet, auth);

        for (int frame = 0; frame < 60; frame++)
            Assert.IsFalse(
                probe.ShouldProbeFloor(false, feet, auth, true),
                "Resting CharInfo pawn must skip full walkable Y collection when unchanged");
    }

    [Test]
    public void Locomotion_requires_probe_every_tick()
    {
        var probe = new CharInfoWalkGroundProbe();
        Vector3 feet = ServerUnity(0f, 0f, 0f);
        probe.MarkAtRestOnFloor(feet, feet);

        Assert.IsTrue(probe.ShouldProbeFloor(true, feet, feet, true));
        Assert.IsTrue(probe.ShouldProbeFloor(true, feet, feet, true));
    }

    [Test]
    public void Server_teleport_invalidates_rest_and_probes_once()
    {
        var probe = new CharInfoWalkGroundProbe();
        Vector3 before = ServerUnity(10f, 10f, 10f);
        Vector3 after = ServerUnity(11f, 10f, 10f);

        probe.MarkAtRestOnFloor(before, before);
        Assert.IsFalse(probe.ShouldProbeFloor(false, before, before, true));

        Assert.IsTrue(probe.ShouldProbeFloor(false, before, after, true));
        probe.MarkAtRestOnFloor(before, after);
        Assert.IsFalse(probe.ShouldProbeFloor(false, before, after, true));
    }

    [Test]
    public void Local_xz_move_without_server_change_forces_probe()
    {
        var probe = new CharInfoWalkGroundProbe();
        Vector3 feet = ServerUnity(0f, 0f, 0f);
        Vector3 shifted = ServerUnity(1f, 0f, 0f);

        probe.MarkAtRestOnFloor(feet, feet);
        Assert.IsFalse(probe.ShouldProbeFloor(false, feet, feet, true));
        Assert.IsTrue(
            probe.ShouldProbeFloor(false, shifted, feet, true),
            "XZ drift must not rest-skip grounding");
    }

    [Test]
    public void Feet_off_walk_mesh_forces_probe_even_when_server_unchanged()
    {
        var probe = new CharInfoWalkGroundProbe();
        Vector3 feet = ServerUnity(5f, 5f, 5f);
        probe.MarkAtRestOnFloor(feet, feet);
        Assert.IsFalse(probe.ShouldProbeFloor(false, feet, feet, feetAlignedWithWalkMesh: true));
        Assert.IsTrue(
            probe.ShouldProbeFloor(false, feet, feet, feetAlignedWithWalkMesh: false),
            "Floating or underground pawns must keep probing");
    }

    [Test]
    public void Invalidate_forces_one_ground_pass()
    {
        var probe = new CharInfoWalkGroundProbe();
        Vector3 feet = ServerUnity(8f, 8f, 8f);
        probe.MarkAtRestOnFloor(feet, feet);
        Assert.IsFalse(probe.ShouldProbeFloor(false, feet, feet, true));

        probe.Invalidate();
        Assert.IsTrue(probe.ShouldProbeFloor(false, feet, feet, true));
    }
}