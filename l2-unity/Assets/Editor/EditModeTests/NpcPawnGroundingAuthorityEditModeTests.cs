using NUnit.Framework;
using UnityEngine;

public sealed class NpcPawnGroundingAuthorityEditModeTests
{
    [Test]
    public void NpcPawnGroundingAuthority_ReplicateGroundedServerY_keeps_XZ_and_grounded_Y()
    {
        Vector3 wire = new Vector3(4f, 2.5f, 8f);
        Vector3 grounded = new Vector3(1f, 10.12f, 3f);
        Vector3 replicated = NpcPawnGroundingAuthority.ReplicateGroundedServerPosition(wire, grounded);
        Assert.AreEqual(10.12f, replicated.y, 1e-4f);
        Assert.AreEqual(wire.x, replicated.x, 1e-4f);
        Assert.AreEqual(wire.z, replicated.z, 1e-4f);
    }
}