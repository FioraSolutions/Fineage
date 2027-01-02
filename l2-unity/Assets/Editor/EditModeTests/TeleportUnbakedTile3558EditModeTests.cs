using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Refs #3558: teleports to unbaked Interlude catalog tiles must not hold the fade overlay indefinitely.</summary>
public sealed class TeleportUnbakedTile3558EditModeTests
{
    const BindingFlags InstanceAny = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    static readonly string[] ReportedUnbakedTiles = { "22_19", "21_25" };

    [Test]
    public void Unbaked_catalog_gap_tile_load_settles_after_error_log(
        [ValueSource(nameof(ReportedUnbakedTiles))] string tile)
    {
        Assume.That(TileStreamingManifest.Contains(tile), Is.False);
        Assume.That(InterludeClientMapCatalog.Contains(tile), Is.True);

        var loaded = new HashSet<string>();
        LogAssert.Expect(LogType.Error, MapTileLoadPolicy.Missing(tile).Message);
        Assert.IsTrue(MapTileStreamingAvailability.IsTileLoadSettled(
            tile, loaded, _ => false, MapTilePrefabTileLoadState.Phase.Idle));
    }

    [Test]
    public void Teleport_session_reaches_fade_in_when_destination_catalog_gap_is_settled(
        [ValueSource(nameof(ReportedUnbakedTiles))] string tile)
    {
        Assume.That(TileStreamingManifest.Contains(tile), Is.False);
        Assume.That(InterludeClientMapCatalog.Contains(tile), Is.True);

        var loaded = new HashSet<string>();
        var wanted = new List<string> { tile };
        LogAssert.Expect(LogType.Error, MapTileLoadPolicy.Missing(tile).Message);
        bool ready = TeleportDestinationReadiness.AreSeamlessTilesReady(
            Vector3.zero,
            loaded,
            (_, list) => list.AddRange(wanted),
            _ => false,
            _ => MapTilePrefabTileLoadState.Phase.Idle);
        Assert.IsTrue(ready, "catalog-gap tile must not block teleport readiness forever");

        var session = new TeleportTransitionSession();
        session.Begin(Vector3.zero, destinationTilesReady: false, planarDistanceL2Uu: 90_000f);
        session.Advance(TeleportTransitionSession.FadeOutSeconds, destinationReady: false);
        session.MarkSnapped();
        session.Advance(0.05f, destinationReady: ready);
        Assert.AreEqual(TeleportTransitionPhase.FadeIn, session.Phase);

        session.Advance(TeleportTransitionSession.FadeInSeconds, destinationReady: true);
        Assert.AreEqual(TeleportTransitionPhase.Idle, session.Phase);
        Assert.AreEqual(0f, session.OverlayAlpha, 1e-4f);
    }

    [Test]
    public void Scene_loader_reports_ready_at_unbaked_tile_center(
        [ValueSource(nameof(ReportedUnbakedTiles))] string tile)
    {
        Assume.That(TileStreamingManifest.Contains(tile), Is.False);
        Assume.That(InterludeClientMapCatalog.Contains(tile), Is.True);

        GameObject loaderGo = new GameObject("SceneLoader3558");
        try
        {
            SceneLoader loader = loaderGo.AddComponent<SceneLoader>();
            SetField(loader, "_streamingBusy", false);
            ((HashSet<string>)typeof(SceneLoader)
                .GetField("_loadedTiles", InstanceAny)
                ?.GetValue(loader))?.Clear();

            Vector3 unityPos = TileCenterUnity(tile);
            LogAssert.Expect(LogType.Error, MapTileLoadPolicy.Missing(tile).Message);
            Assert.IsTrue(loader.AreSeamlessTilesReadyAt(unityPos));
        }
        finally
        {
            Object.DestroyImmediate(loaderGo);
        }
    }

    [Test]
    public void Streaming_catalog_tile_still_waits_until_loaded_or_timeout()
    {
        const string tile = "22_22";
        Assume.That(TileStreamingManifest.Contains(tile), Is.True);

        var loaded = new HashSet<string>();
        Assert.IsFalse(MapTileStreamingAvailability.IsTileLoadSettled(
            tile, loaded, _ => true, MapTilePrefabTileLoadState.Phase.Idle));

        var session = new TeleportTransitionSession();
        session.Begin(Vector3.zero, destinationTilesReady: false, planarDistanceL2Uu: 90_000f);
        session.Advance(TeleportTransitionSession.FadeOutSeconds, destinationReady: false);
        session.MarkSnapped();
        session.Advance(TeleportTransitionSession.MaxWaitReadySeconds + 0.5f, destinationReady: false);
        Assert.AreEqual(TeleportTransitionPhase.FadeIn, session.Phase);
    }

    static Vector3 TileCenterUnity(string tile)
    {
        int sep = tile.IndexOf('_');
        int tileX = int.Parse(tile.Substring(0, sep));
        int tileY = int.Parse(tile.Substring(sep + 1));
        float x = (tileX - 20) * VectorUtils.SwTileSizeUu + VectorUtils.SwTileSizeUu * 0.5f;
        float y = (tileY - 18) * VectorUtils.SwTileSizeUu + VectorUtils.SwTileSizeUu * 0.5f;
        return VectorUtils.ConvertPosToUnity(new Vector3(x, y, 0f));
    }

    static void SetField(object target, string name, object value) =>
        target.GetType().GetField(name, InstanceAny)?.SetValue(target, value);
}