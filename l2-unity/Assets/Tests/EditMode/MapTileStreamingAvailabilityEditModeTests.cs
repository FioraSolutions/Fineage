using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class MapTileStreamingAvailabilityEditModeTests
{
    [Test]
    public void Should_schedule_load_skips_loaded_unauthored_and_failed()
    {
        var loaded = new HashSet<string> { "22_22" };
        Assert.IsFalse(MapTileStreamingAvailability.ShouldScheduleLoad(
            "22_22", loaded, _ => true, MapTilePrefabTileLoadState.Phase.Idle));
        Assert.IsFalse(MapTileStreamingAvailability.ShouldScheduleLoad(
            "99_99", loaded, _ => false, MapTilePrefabTileLoadState.Phase.Idle));
        Assert.IsFalse(MapTileStreamingAvailability.ShouldScheduleLoad(
            "22_23", loaded, _ => true, MapTilePrefabTileLoadState.Phase.Failed));
        Assert.IsTrue(MapTileStreamingAvailability.ShouldScheduleLoad(
            "22_23", loaded, _ => true, MapTilePrefabTileLoadState.Phase.Idle));
    }

    [Test]
    public void Is_tile_load_settled_treats_failed_as_finished()
    {
        var loaded = new HashSet<string>();
        Assert.IsTrue(MapTileStreamingAvailability.IsTileLoadSettled(
            "10_10", loaded, _ => false, MapTilePrefabTileLoadState.Phase.Idle));
        Assert.IsTrue(MapTileStreamingAvailability.IsTileLoadSettled(
            "22_22", loaded, _ => true, MapTilePrefabTileLoadState.Phase.Failed));
        Assert.IsFalse(MapTileStreamingAvailability.IsTileLoadSettled(
            "22_22", loaded, _ => true, MapTilePrefabTileLoadState.Phase.Idle));
        Assert.IsTrue(MapTileStreamingAvailability.IsTileLoadSettled(
            "22_22", new HashSet<string> { "22_22" }, _ => true, MapTilePrefabTileLoadState.Phase.Idle));
    }

    [Test]
    public void Is_tile_load_settled_in_client_tile_missing_from_streaming_catalog_logs_and_is_settled()
    {
        const string tile = "19_20";
        Assume.That(TileStreamingManifest.Contains(tile), Is.False);
        Assume.That(InterludeClientMapCatalog.Contains(tile), Is.True);

        var loaded = new HashSet<string>();
        LogAssert.Expect(LogType.Error, MapTileLoadPolicy.Missing(tile).Message);
        Assert.IsTrue(MapTileStreamingAvailability.IsTileLoadSettled(
            tile, loaded, _ => false, MapTilePrefabTileLoadState.Phase.Idle));
    }
}