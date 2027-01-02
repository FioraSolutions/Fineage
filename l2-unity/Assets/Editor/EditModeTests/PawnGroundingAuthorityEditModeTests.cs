using NUnit.Framework;
using UnityEngine;

public sealed class PawnGroundingAuthorityEditModeTests
{
    [Test]
    public void DeckAnchor_nearest_fallback_lifts_to_deck_never_pulls_down_to_lower_terrain()
    {
        int layer = LayerMask.NameToLayer("Terrain");
        if (layer < 0)
            layer = 0;

        float x = 9100f;
        float z = 9100f;
        float hallFloor = -59.59f;
        float terrain = hallFloor - 1.9f;

        GameObject terrainSlab = GameObject.CreatePrimitive(PrimitiveType.Cube);
        terrainSlab.layer = layer;
        terrainSlab.transform.position = new Vector3(x, terrain - 0.5f, z);
        terrainSlab.transform.localScale = new Vector3(12f, 1f, 12f);

        GameObject floorSlab = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floorSlab.layer = layer;
        floorSlab.transform.position = new Vector3(x, hallFloor - 0.5f, z);
        floorSlab.transform.localScale = new Vector3(12f, 1f, 12f);
        Physics.SyncTransforms();

        try
        {
            var identity = new EntityIdentity
            {
                Id = 880_217_101,
                NpcId = 30008,
                EntityType = EntityType.NPC,
                Name = "Roien",
            };
            Vector3 wire = new Vector3(x, hallFloor, z);
            identity.SetServerPosition(wire);

            PawnGroundingAuthority.GroundResolveResult resolved = PawnGroundingAuthority.ResolveWalkRoot(
                identity,
                wire,
                hallFloor,
                null,
                null,
                PawnGroundingAuthority.GroundingWirePolicy.DeckAnchorWins);

            Assert.IsTrue(resolved.WalkableFound);
            Assert.AreEqual(hallFloor, resolved.Root.y, 0.06f);
            Assert.Greater(resolved.Root.y, terrain + 0.5f);
        }
        finally
        {
            Object.DestroyImmediate(floorSlab);
            Object.DestroyImmediate(terrainSlab);
        }
    }

    [Test]
    public void DeckAnchor_nearest_fallback_still_lifts_when_TryPick_misses_large_wire_error()
    {
        int layer = LayerMask.NameToLayer("Terrain");
        if (layer < 0)
            layer = 0;

        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.layer = layer;
        floor.transform.position = new Vector3(0f, 9.5f, 0f);
        floor.transform.localScale = new Vector3(20f, 1f, 20f);
        Physics.SyncTransforms();

        try
        {
            var identity = new EntityIdentity { Id = 880_311_802, NpcId = 20001, EntityType = EntityType.Monster };
            Vector3 wire = new Vector3(0f, 4f, 0f);
            identity.SetServerPosition(wire);

            PawnGroundingAuthority.GroundResolveResult resolved = PawnGroundingAuthority.ResolveWalkRoot(
                identity,
                wire,
                4f,
                null,
                null,
                PawnGroundingAuthority.GroundingWirePolicy.DeckAnchorWins);

            Assert.IsTrue(resolved.WalkableFound);
            Assert.AreEqual(10f, resolved.Root.y, 1e-3f);
        }
        finally
        {
            Object.DestroyImmediate(floor);
        }
    }
    [Test]
    public void PawnGroundingAuthority_ReplicateGroundedServerY_keeps_XZ_and_grounded_Y()
    {
        Vector3 wire = new Vector3(4f, 2.5f, 8f);
        Vector3 grounded = new Vector3(1f, 10.12f, 3f);
        Vector3 replicated = PawnGroundingAuthority.ReplicateGroundedServerPosition(wire, grounded);
        Assert.AreEqual(10.12f, replicated.y, 1e-4f);
        Assert.AreEqual(wire.x, replicated.x, 1e-4f);
        Assert.AreEqual(wire.z, replicated.z, 1e-4f);
    }
}