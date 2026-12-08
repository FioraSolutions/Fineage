using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Pins the tile-placement gate. A terrain silently built at the Unity origin is the regression this
/// replaces, so both the missing-`Location` case and the off-grid case must throw and name the tile.
/// </summary>
public sealed class L2TerrainPlacementEditModeTests
{
    private const string TileId = "17_21";

    // 17_21 on the world grid: X = 16384 + (17 - 20) * 32768, Y = 16384 + (21 - 18) * 32768.
    private static readonly Vector3 OnGrid = new Vector3(-81920f, 114688f, 160.6513f);

    [Test]
    public void Metadata_without_Location_throws_naming_the_tile_and_the_file()
    {
        const string path = "/maps/17_21/Meta/17_21.t3d";

        var ex = Assert.Throws<InvalidDataException>(
            () => L2TerrainPlacement.RequireLocation(TileId, path, false, Vector3.zero));

        StringAssert.Contains(TileId, ex.Message);
        StringAssert.Contains(path, ex.Message);
        StringAssert.Contains("Location", ex.Message);
    }

    [Test]
    public void Location_that_agrees_with_the_grid_is_returned_unchanged()
    {
        Vector3 placed = L2TerrainPlacement.RequireLocation(TileId, "any", true, OnGrid);

        Assert.AreEqual(OnGrid, placed);
    }

    [Test]
    public void Location_whose_X_disagrees_with_the_tile_id_throws()
    {
        var offGrid = new Vector3(OnGrid.x + 32768f, OnGrid.y, OnGrid.z);

        var ex = Assert.Throws<System.InvalidOperationException>(
            () => L2TerrainPlacement.RequireLocation(TileId, "any", true, offGrid));

        StringAssert.Contains(TileId, ex.Message);
    }

    [Test]
    public void Location_whose_Y_disagrees_with_the_tile_id_throws()
    {
        var offGrid = new Vector3(OnGrid.x, OnGrid.y - 32768f, OnGrid.z);

        var ex = Assert.Throws<System.InvalidOperationException>(
            () => L2TerrainPlacement.RequireLocation(TileId, "any", true, offGrid));

        StringAssert.Contains(TileId, ex.Message);
    }

    [Test]
    public void Map_without_grid_coordinates_takes_its_location_as_the_only_position()
    {
        // The rule is data-driven: an id that carries no XX_YY has no grid coordinate to check
        // against, so the metadata Location is the position. The login lobby is one such map.
        var offGrid = new Vector3(-16384f, 245760f, 160.651276f);

        Vector3 placed = L2TerrainPlacement.RequireLocation("l2_lobby", "any", true, offGrid);

        Assert.AreEqual(offGrid, placed);
    }

    [Test]
    public void Map_without_grid_coordinates_still_requires_a_Location()
    {
        var ex = Assert.Throws<System.IO.InvalidDataException>(
            () => L2TerrainPlacement.RequireLocation("l2_lobby", "Lobby/Meta/TerrainInfo0.txt", false, Vector3.zero));

        StringAssert.Contains("l2_lobby", ex.Message);
        StringAssert.Contains("TerrainInfo0.txt", ex.Message);
    }

    [Test]
    public void Origin_tile_maps_to_the_half_tile_centre()
    {
        Vector2 grid = L2TerrainTilePosition.GridUu("20_18");

        Assert.AreEqual(16384f, grid.x);
        Assert.AreEqual(16384f, grid.y);
    }

    [Test]
    public void Sheet_size_is_pixels_times_scale_not_quads_times_scale()
    {
        var grid = new TerrainGridSpec(256, 256);

        Vector3 sheet = grid.SheetSizeUu(new Vector3(64f, 64f, 128f));

        // 256 * 64 = 16384, never 255 * 64 = 16320: a 255-based extent pulls every tile one quad
        // short and brings the seams back.
        Assert.AreEqual(16384f, sheet.x);
        Assert.AreEqual(16384f, sheet.y);
        Assert.AreEqual(32768f, sheet.z);
        Assert.AreEqual(255, grid.QuadsX);
    }

    [Test]
    public void Login_vista_corner_matches_the_committed_reference()
    {
        // LoginVista.json: location (-16384, 245760, 160.651276), scale (64, 64, 128), heightmap 256.
        var grid = new TerrainGridSpec(256, 256);
        var location = new Vector3(-16384f, 245760f, 160.651276f);
        Vector3 sheet = grid.SheetSizeUu(new Vector3(64f, 64f, 128f));

        Vector3 corner = L2Ue2Terrain.UnityCorner(location, sheet);

        // UE -> Unity: X = UE Y, Y = UE Z, Z = UE X, scaled by L2WorldUnits.UuToUnity.
        Assert.AreEqual((245760f - 16384f / 2f) * L2WorldUnits.UuToUnity, corner.x, 0.01f);
        Assert.AreEqual((160.651276f - 32768f / 2f) * L2WorldUnits.UuToUnity, corner.y, 0.01f);
        Assert.AreEqual((-16384f - 16384f / 2f) * L2WorldUnits.UuToUnity, corner.z, 0.01f);
    }
}
