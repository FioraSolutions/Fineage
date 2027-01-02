#if UNITY_EDITOR
using System.IO;
using NUnit.Framework;
using UnityEngine;

public sealed class L2TerrainHeightAvailabilityEditModeTests
{
    const string TempTile = "fineage_test_terrain_height_unavailable";

    string _metaDir;

    [SetUp]
    public void SetUp()
    {
        _metaDir = L2InterludeMapPaths.MetaAbsoluteFolder(TempTile);
        Directory.CreateDirectory(_metaDir);
    }

    [TearDown]
    public void TearDown()
    {
        string marker = Path.Combine(_metaDir, L2TerrainHeightAvailability.MarkerFileName);
        if (File.Exists(marker))
            File.Delete(marker);
        if (Directory.Exists(_metaDir))
            Directory.Delete(_metaDir, recursive: true);
        string tileDir = Path.GetDirectoryName(_metaDir);
        if (Directory.Exists(tileDir) && Directory.GetFileSystemEntries(tileDir).Length == 0)
            Directory.Delete(tileDir);
    }

    [Test]
    public void Marker_absent_means_height_may_be_baked()
    {
        Assert.IsFalse(
            L2TerrainHeightAvailability.TryReadUnavailable(TempTile, out _, out _));
    }

    [Test]
    public void Marker_present_reports_reason()
    {
        string json =
            "{\n"
            + "  \"tile_id\": \"" + TempTile + "\",\n"
            + "  \"terrain_map\": \"T_19_11.Height.19_11\",\n"
            + "  \"height_utx\": \"t_19_11\",\n"
            + "  \"reason\": \"Retail client has no t_19_11.utx\"\n"
            + "}\n";
        File.WriteAllText(Path.Combine(_metaDir, L2TerrainHeightAvailability.MarkerFileName), json);
        Assert.IsTrue(
            L2TerrainHeightAvailability.TryReadUnavailable(TempTile, out string tm, out string reason));
        Assert.AreEqual("T_19_11.Height.19_11", tm);
        StringAssert.Contains("t_19_11", reason);
    }
}
#endif