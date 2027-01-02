using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2290 — UE2-style PHYS_Walking rest: stationary NPC/monster gravity must not probe every frame.
/// </summary>
public sealed class IdlePawnGroundStability2290EditModeTests
{
    static Vector3 ServerUnity(float xUu, float yUu, float zUu) =>
        VectorUtils.ConvertPosToUnity(new Vector3(xUu, yUu, zUu));

    [Test]
    public void Stationary_at_rest_skips_subsequent_floor_probes()
    {
        var rest = new NpcGravityRestingAtFloor();
        Vector3 auth = ServerUnity(100f, -3000f, 200f);

        Assert.IsTrue(rest.ShouldProbeFloor(locomotionActive: false, auth));
        rest.MarkAtRestOnFloor(auth);

        for (int frame = 0; frame < 60; frame++)
            Assert.IsFalse(
                rest.ShouldProbeFloor(locomotionActive: false, auth),
                "Idle rested pawn must not be re-probed when server authority is unchanged");
    }

    [Test]
    public void Locomotion_clears_rest_and_requires_probes_each_tick()
    {
        var rest = new NpcGravityRestingAtFloor();
        Vector3 auth = ServerUnity(50f, 100f, 50f);
        rest.MarkAtRestOnFloor(auth);

        Assert.IsTrue(rest.ShouldProbeFloor(locomotionActive: true, auth));
        Assert.IsFalse(rest.IsAtRestOnFloor);
        Assert.IsTrue(rest.ShouldProbeFloor(locomotionActive: true, auth));
    }

    [Test]
    public void Server_authority_move_invalidates_rest_and_probes_once()
    {
        var rest = new NpcGravityRestingAtFloor();
        Vector3 before = ServerUnity(10f, 10f, 10f);
        Vector3 after = ServerUnity(11f, 10f, 10f);

        rest.MarkAtRestOnFloor(before);
        Assert.IsFalse(rest.ShouldProbeFloor(false, before));

        Assert.IsTrue(rest.ShouldProbeFloor(false, after));
        rest.MarkAtRestOnFloor(after);
        Assert.IsFalse(rest.ShouldProbeFloor(false, after));
    }

    [Test]
    public void Stop_after_move_settles_once_then_holds()
    {
        var rest = new NpcGravityRestingAtFloor();
        Vector3 auth = ServerUnity(0f, 0f, 0f);

        Assert.IsTrue(rest.ShouldProbeFloor(true, auth));
        Assert.IsTrue(rest.ShouldProbeFloor(true, auth));

        Assert.IsTrue(rest.ShouldProbeFloor(false, auth));
        rest.MarkAtRestOnFloor(auth);

        Assert.IsFalse(rest.ShouldProbeFloor(false, auth));
        Assert.IsFalse(rest.ShouldProbeFloor(false, auth));
    }

    [Test]
    public void Invalidate_at_rest_forces_one_ground_pass()
    {
        var rest = new NpcGravityRestingAtFloor();
        Vector3 auth = ServerUnity(5f, 5f, 5f);
        rest.MarkAtRestOnFloor(auth);
        Assert.IsFalse(rest.ShouldProbeFloor(false, auth));

        rest.InvalidateAtRest();
        Assert.IsTrue(rest.ShouldProbeFloor(false, auth));
    }

    [Test]
    public void Feet_off_walk_mesh_forces_probe_even_when_server_authority_unchanged()
    {
        var rest = new NpcGravityRestingAtFloor();
        Vector3 auth = ServerUnity(0f, 0f, 0f);
        rest.MarkAtRestOnFloor(auth);
        Assert.IsFalse(rest.ShouldProbeFloor(false, auth, feetAlignedWithWalkMesh: true));
        Assert.IsTrue(
            rest.ShouldProbeFloor(false, auth, feetAlignedWithWalkMesh: false),
            "Underground or floating pawns must not rest-skip floor recovery (#3118)");
    }
}