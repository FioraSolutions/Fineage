using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2394 Dwarf newbie training deck (tile 23_12): gremlin spawns from Mobius Gremlins.xml use Z=-604 while
/// Interlude static meshes at the same XY sit on the raised platform (DW_plane Z≈-435.8 UU, map-regions dwarf
/// spawn Z=-400 UU). Backend geodata near the platform is below the deck; client grounding must stack to the
/// visible walkable surface instead of locking to the mine shell the server height matched.
/// </summary>
public sealed class DwarfStartingGremlinGroundingEditModeTests
{
    const int Gremlin93179X = 108737;
    const int Gremlin93179Y = -173918;
    const int MobiusSpawnZ = -604;
    const int PlaytestWireZ = -544;
    const int MapRegionSpawnZ = -400;
    const float DwPlaneZ = -435.795288f;

    [Test]
    public void Interlude_DW_plane_mesh_height_matches_reported_client_floor()
    {
        string gz = Path.GetFullPath(Path.Combine(
            Application.dataPath,
            "..",
            "docs",
            "interlude-ref",
            "world",
            "maps",
            "23_12.unr.json.gz"));
        Assert.IsTrue(File.Exists(gz), "missing catalog dump " + gz);

        string text;
        using (var stream = File.OpenRead(gz))
        using (var gzip = new GZipStream(stream, CompressionMode.Decompress))
        using (var reader = new StreamReader(gzip, Encoding.UTF8))
            text = reader.ReadToEnd();

        Match m = Regex.Match(
            text,
            @"""ref""\s*:\s*""[^""]*DW_plane""[\s\S]*?""name""\s*:\s*""Location""[\s\S]*?""z""\s*:\s*(-?\d+(?:\.\d+)?)",
            RegexOptions.CultureInvariant);
        Assert.IsTrue(m.Success, "DW_plane StaticMeshActor missing from 23_12.unr.json.gz");
        float z = float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        Assert.AreEqual(DwPlaneZ, z, 0.05f);
    }

    [Test]
    public void Grounding_stacks_gremlin_wire_z_to_platform_height_not_mine_shell()
    {
        float mineY = PlaytestWireZ * L2WorldUnits.UuToUnity;
        float deckY = DwPlaneZ * L2WorldUnits.UuToUnity;
        float picked = WorldGrounding.PickHeight(mineY, new List<float> { mineY, deckY });
        Assert.AreEqual(deckY, picked, 0.02f,
            "gremlin at (" + Gremlin93179X + "," + Gremlin93179Y + ") must use platform walk Y, not Z=" + PlaytestWireZ);
    }

    [Test]
    public void Player_spawn_height_is_above_mobius_spawn_row_z()
    {
        Assert.Greater(MapRegionSpawnZ, MobiusSpawnZ,
            "Mobius training_hall_gremlins.xml keeps Z=" + MobiusSpawnZ + "; dwarf newbie spawns use map-regions Z="
            + MapRegionSpawnZ);
        Assert.Greater(DwPlaneZ, MobiusSpawnZ);
    }
}