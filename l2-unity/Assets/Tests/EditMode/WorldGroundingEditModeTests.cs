using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Pure grounding picker: server Y is authority, nearest walkable within
/// snap range wins, near-ties prefer the higher deck, a miss keeps server Y.
/// </summary>
public sealed class WorldGroundingEditModeTests
{
    [Test]
    public void Empty_or_null_keeps_server_y()
    {
        Assert.AreEqual(10f, WorldGrounding.PickHeight(10f, null));
        Assert.AreEqual(10f, WorldGrounding.PickHeight(10f, new List<float>()));
    }

    [Test]
    public void Nearest_hit_within_tolerance_is_chosen()
    {
        var ys = new List<float> { 1f, 9.4f, 20f };
        Assert.AreEqual(9.4f, WorldGrounding.PickHeight(10f, ys), 0.001f);
    }

    [Test]
    public void Hit_outside_tolerance_is_ignored()
    {
        float server = 10f;
        var ys = new List<float> { server - WorldGrounding.SnapToleranceMeters - 0.5f };
        Assert.AreEqual(server, WorldGrounding.PickHeight(server, ys), 0.001f);
    }

    [Test]
    public void Hit_on_tolerance_is_accepted()
    {
        float server = 10f;
        float hit = server - WorldGrounding.SnapToleranceMeters;
        Assert.AreEqual(hit, WorldGrounding.PickHeight(server, new List<float> { hit }), 0.001f);
    }

    [Test]
    public void Elevated_walk_deck_steps_up_when_server_z_sits_on_geodata_under_platform()
    {
        float server = -4.57f;
        float terrain = -4.73f;
        float platform = -3.66f;
        var ys = new List<float> { terrain, platform };
        float picked = WorldGrounding.PickHeight(server, ys);
        Assert.AreEqual(platform, picked, 0.001f,
            "Orc plaza–style deck: geodata under the mesh must not snap to terrain below the platform");
    }

    [Test]
    public void Elevated_walk_deck_rule_does_not_raise_pawn_standing_on_lower_floor()
    {
        float server = 20f;
        float lower = 19f;
        float upper = 22f;
        Assert.AreEqual(lower, WorldGrounding.PickHeight(server, new List<float> { lower, upper }), 0.001f);
    }

    [Test]
    public void Near_tie_prefers_the_higher_deck()
    {
        float server = 10f;
        float lower = 9.7f;
        float higher = 10.2f;
        Assert.LessOrEqual(Mathf.Abs(higher - lower), WorldGrounding.NearTieMeters);
        float picked = WorldGrounding.PickHeight(server, new List<float> { lower, higher });
        Assert.AreEqual(higher, picked, 0.001f);
    }

    [Test]
    public void Human_fighter_spawn_gremlin_does_not_snap_up_onto_adjacent_central_ledge()
    {
        // Talking Island HF spawn (17_25 SI_Fighter_In): Gremlin spawn Z = -3148 UU (-59.96 m),
        // hall floor = -59.69 m, central concrete ledge rim = -58.97 m (#2247).
        float serverY = -59.96f;
        float hallFloor = -59.69f;
        float centralLedgeRim = -58.97f;
        var ys = new List<float> { hallFloor, centralLedgeRim };

        Assert.AreEqual(hallFloor, WorldGrounding.PickHeight(serverY, ys), 0.001f,
            "Gremlin spawning on the hall floor must not be pulled up onto the central concrete ledge");
    }

    [Test]
    public void Floor_pawn_never_snaps_up_onto_overhanging_concrete_ledge_when_floor_is_present()
    {
        // Talking Island HF spawn (17_25 SI_Fighter_Hall): floor = -59.69 m, serverY slightly above floor,
        // overhead concrete slab at -55.29 m (still within 4.2 m downward tolerance, > 1.5 m upward) (#2247).
        float serverY = -59.50f;
        float hallFloor = -59.69f;
        float overhangingLedge = -55.29f;
        var ys = new List<float> { hallFloor, overhangingLedge };

        Assert.AreEqual(hallFloor, WorldGrounding.PickHeight(serverY, ys), 0.001f,
            "Elevated deck rule must never lift a floor pawn onto an overhanging ledge > 1.5 m above");
    }

    [Test]
    public void Single_hit_raised_ledge_above_max_upward_snap_is_rejected_and_keeps_server_y()
    {
        // When only an elevated concrete ledge above serverY is hit (no floor collider under the edge),
        // upward snap beyond MaxUpwardSnapMeters must be rejected rather than teleporting the mob up (#2247).
        float serverY = -59.12f;
        float raisedLedge = serverY + WorldGrounding.MaxUpwardSnapMeters + 0.5f;
        var ys = new List<float> { raisedLedge };

        Assert.IsFalse(WorldGrounding.TryPick(serverY, ys, out float picked));
        Assert.AreEqual(serverY, picked, 0.001f);
        Assert.AreEqual(serverY, WorldGrounding.PickHeight(serverY, ys), 0.001f);
    }

    [Test]
    public void Gentle_floor_slope_within_upward_and_downward_range_still_grounds_cleanly()
    {
        float serverY = -59.12f;
        float gentleUphill = serverY + 0.45f;
        float gentleDownhill = serverY - 0.55f;

        Assert.IsTrue(WorldGrounding.TryPick(serverY, new List<float> { gentleUphill }, out float upPicked));
        Assert.AreEqual(gentleUphill, upPicked, 0.001f);

        Assert.IsTrue(WorldGrounding.TryPick(serverY, new List<float> { gentleDownhill }, out float downPicked));
        Assert.AreEqual(gentleDownhill, downPicked, 0.001f);
    }

    [Test]
    public void Pick_floor_below_selects_highest_deck_under_server_y()
    {
        float server = 20f;
        var ys = new List<float> { 10f, 12f, 25f };
        Assert.IsTrue(WorldGrounding.TryPickFloorBelow(server, ys, out float floor));
        Assert.AreEqual(12f, floor, 0.001f);
    }

    [Test]
    public void Pick_floor_below_rejects_surfaces_above_body_height()
    {
        float server = 10f;
        var ys = new List<float> { 15f, 18f };
        Assert.IsFalse(WorldGrounding.TryPickFloorBelow(server, ys, out _));
    }

    [Test]
    public void Nearest_walkable_reports_closest_hit_for_diagnostics()
    {
        var ys = new List<float> { 1f, 9f, 30f };
        Assert.IsTrue(WorldGrounding.TryGetNearestWalkableY(10f, ys, out float nearest));
        Assert.AreEqual(9f, nearest, 0.001f);
    }

    [Test]
    public void Nameplate_height_from_collision_height_is_stable()
    {
        // npcgrp already in meters: 0.5 m half-height → 1 m + name offset above feet.
        float nameOffset = L2NameplateAnchor.DefaultHeadHeightOffsetMeters;
        float fromFeet = L2NameplateAnchor.HeightFromFeet(0.5f, nameOffset);
        Assert.AreEqual(1f + nameOffset, fromFeet, 0.001f);

        // Raw Interlude UU half-height 26.25 → 0.5 m.
        float fromUu = L2NameplateAnchor.HeightFromFeet(26.25f, nameOffset);
        Assert.AreEqual(fromFeet, fromUu, 0.001f);
    }

    [Test]
    public void Elevated_walk_deck_steps_up_when_server_z_sits_slightly_below_terrain_under_platform()
    {
        // Geodata 8 UU quantization can place server Y slightly below terrain under a raised plaza (#2529).
        float server = -4.57f;
        float terrain = -4.55f;
        float platform = -3.66f;
        float picked = WorldGrounding.PickHeight(server, new List<float> { terrain, platform });
        Assert.AreEqual(platform, picked, 0.001f);
    }

    [Test]
    public void Elevated_walk_deck_steps_up_when_server_z_is_more_than_30cm_above_terrain_under_platform()
    {
        float server = -4.57f;
        float terrain = -4.98f;
        float platform = -3.66f;
        float picked = WorldGrounding.PickHeight(server, new List<float> { terrain, platform });
        Assert.AreEqual(platform, picked, 0.001f);
    }

    [Test]
    public void Elevated_walk_deck_stops_at_plaza_and_never_jumps_to_overhead_canopy()
    {
        // Orc plaza with overhead canopy still within SnapToleranceMeters (#2529).
        float server = -4.57f;
        float terrain = -4.73f;
        float platform = -3.66f;
        float canopy = -1.00f;
        float picked = WorldGrounding.PickHeight(server, new List<float> { terrain, platform, canopy });
        Assert.AreEqual(platform, picked, 0.001f);
    }

    [Test]
    public void Two_story_lower_floor_never_teleports_to_upper_story_even_when_server_z_is_near_lower_floor()
    {
        float server = 19.15f;
        float lower = 19.0f;
        float upper = 22.0f;
        float picked = WorldGrounding.PickHeight(server, new List<float> { lower, upper });
        Assert.AreEqual(lower, picked, 0.001f);
    }

    [Test]
    public void Multi_layer_solid_deck_within_thickness_cap_picks_top_walkable_surface()
    {
        float server = -4.90f;
        float terrain = -5.00f;
        float foundation = -4.35f;
        float plazaTop = -3.66f;
        float picked = WorldGrounding.PickHeight(server, new List<float> { terrain, foundation, plazaTop });
        Assert.AreEqual(plazaTop, picked, 0.001f);
    }

    [Test]
    public void Plaza_packet_height_steps_from_snapped_terrain_to_signalfire_deck()
    {
        // Adventure Guildsman (31784) Orc Village: packet Z on the deck while nearest tolerance hit
        // can be terrain ~0.86 m below the Orc_signalfire walk mesh (#2529).
        float serverPacketY = -192f * L2WorldUnits.UuToUnity;
        float terrain = -5.15f;
        float signalfireDeck = -4.2871837615966797f;
        float picked = WorldGrounding.PickHeight(serverPacketY, new List<float> { terrain, signalfireDeck });
        Assert.AreEqual(signalfireDeck, picked, 0.001f);
    }

    [Test]
    public void Plaza_packet_height_steps_to_deck_when_terrain_is_nearest_tolerance_hit()
    {
        float serverPacketY = -192f * L2WorldUnits.UuToUnity;
        float terrain = -5.15f;
        float signalfireDeck = -4.2871837615966797f;
        // Force terrain as the |ΔY| winner while still within snap range of both.
        float geodataNearTerrain = -5.12f;
        float picked = WorldGrounding.PickHeight(geodataNearTerrain, new List<float> { terrain, signalfireDeck });
        Assert.AreEqual(signalfireDeck, picked, 0.001f);
    }

    [Test]
    public void Shop_floor_at_server_height_wins_over_counter_within_deck_thickness()
    {
        // Gludio armor/weapon shops (#2711): spawn Z = -3107 UU on the floor behind the counter.
        float server = -3107f * L2WorldUnits.UuToUnity;
        float shopFloor = server;
        float counterTop = server + 1.05f;
        var ys = new List<float> { shopFloor, counterTop };
        Assert.AreEqual(shopFloor, WorldGrounding.PickHeight(server, ys), 0.001f);
    }

    [Test]
    public void Slightly_below_shop_floor_snaps_to_floor_not_counter()
    {
        float floor = -3107f * L2WorldUnits.UuToUnity;
        // Within geodata quantization above the picked floor (#2711); farther drops use the same downward snap.
        float server = floor - 0.01f;
        float counterTop = floor + 1.05f;
        Assert.AreEqual(floor, WorldGrounding.PickHeight(server, new List<float> { floor, counterTop }), 0.001f);
    }

    [Test]
    public void Dion_plaza_geodata_under_thin_stone_cap_steps_to_walk_deck_not_lower_brush()
    {
        // Town of Dion plaza playtest tile (20_22, ~-3132 UU): packet/geodata Y can sit a few UU below
        // the walkable stone cap while the nearest probe hit is the brush/terrain under the platform (#3547).
        float server = -3132f * L2WorldUnits.UuToUnity;
        float lowerBrush = server - 0.10f;
        float stoneCap = server + 0.20f;
        float picked = WorldGrounding.PickHeight(server, new List<float> { lowerBrush, stoneCap });
        Assert.AreEqual(stoneCap, picked, 0.001f,
            "Sub-epsilon geodata under a thin plaza deck must step onto the stone walk mesh, not stay on brush below");
    }
}
