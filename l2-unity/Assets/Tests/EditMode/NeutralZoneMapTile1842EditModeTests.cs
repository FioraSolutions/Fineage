using NUnit.Framework;
using UnityEngine;

/// <summary>Refs #1842: Neutral Zone (Elven / Dark Elf border) maps to Interlude tile 19_20.</summary>
public sealed class NeutralZoneMapTile1842EditModeTests
{
    const string NeutralZoneTile = "19_20";

    /// <summary>huntingzone-e.tsv id 66 — The Neutral Zone.</summary>
    static readonly Vector3 NeutralZoneHuntingZoneL2 = new Vector3(-10612f, 75881f, -3592f);

    /// <summary>Questname-e.tsv Palus Knight trial objective in the Neutral Zone.</summary>
    static readonly Vector3 NeutralZoneQuestAnchorL2 = new Vector3(-10743f, 85772f, -3596f);

    [Test]
    public void Interlude_neutral_zone_hunting_spot_resolves_to_tile_19_20()
    {
        Assert.AreEqual(NeutralZoneTile, VectorUtils.GetSwMapName(NeutralZoneHuntingZoneL2));
    }

    [Test]
    public void Interlude_neutral_zone_quest_anchor_resolves_to_tile_19_20()
    {
        Assert.AreEqual(NeutralZoneTile, VectorUtils.GetSwMapName(NeutralZoneQuestAnchorL2));
    }

    [Test]
    public void Interlude_zonename_dat_world_grid_for_neutral_zone_is_19_20()
    {
        Assert.AreEqual(NeutralZoneTile, VectorUtils.FormatSwMapName(19, 20));
    }

    [Test]
    public void Neutral_zone_tile_is_in_client_catalog_but_not_yet_in_streaming_manifest()
    {
        Assume.That(InterludeClientMapCatalog.Contains(NeutralZoneTile), Is.True);
        Assume.That(TileStreamingManifest.Contains(NeutralZoneTile), Is.False);
    }

    [Test]
    public void Neutral_zone_unity_position_is_catalog_gap_for_seamless_teleport_readiness()
    {
        Vector3 unity = VectorUtils.ConvertPosToUnity(NeutralZoneHuntingZoneL2);
        bool gap = TeleportDestinationReadiness.HasPendingShipTileInSeamlessSet(
            unity,
            (l2, list) => list.Add(VectorUtils.GetSwMapName(l2)));
        Assert.IsTrue(gap);
    }
}