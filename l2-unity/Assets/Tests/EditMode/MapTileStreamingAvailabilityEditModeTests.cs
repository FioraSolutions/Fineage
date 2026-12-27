using System.Collections.Generic;
using NUnit.Framework;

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
            "99_99", loaded, _ => false, MapTilePrefabTileLoadState.Phase.Idle));
        Assert.IsTrue(MapTileStreamingAvailability.IsTileLoadSettled(
            "22_22", loaded, _ => true, MapTilePrefabTileLoadState.Phase.Failed));
        Assert.IsFalse(MapTileStreamingAvailability.IsTileLoadSettled(
            "22_22", loaded, _ => true, MapTilePrefabTileLoadState.Phase.Idle));
        Assert.IsTrue(MapTileStreamingAvailability.IsTileLoadSettled(
            "22_22", new HashSet<string> { "22_22" }, _ => true, MapTilePrefabTileLoadState.Phase.Idle));
    }
}