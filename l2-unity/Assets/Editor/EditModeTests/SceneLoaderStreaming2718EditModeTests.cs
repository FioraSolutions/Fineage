using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #2718: standing on a catalog-missing tile must not permanently disable world streaming.
/// </summary>
public sealed class SceneLoaderStreaming2718EditModeTests
{
    const string MissingTile = "99_99";
    const string AuthoredTile = "22_22";
    const string MissingStandingNearAuthoredNeighbor = "15_24";
    const string AuthoredNeighborOfMissingStanding = "16_24";

    const BindingFlags InstanceAny = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    const BindingFlags StaticAny = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    GameObject _loaderGo;
    GameObject _pawnGo;
    SceneLoader _loader;
    PlayerController _pawn;

    PlayerController _previousPlayer;

    [SetUp]
    public void SetUp()
    {
        WorldTransitionOverlay.ResetForEditModeTests();
        L2ZoneRender.ResetForEditModeTests();
        StudioListenerLifecycle.ResetForEditModeTests();
        AudioListenerLifecycle.ResetForEditModeTests();
        _previousPlayer = ControllerPacketServices.Player;

        _loaderGo = new GameObject("SceneLoader2718");
        _loader = _loaderGo.AddComponent<SceneLoader>();

        _pawnGo = new GameObject("SceneLoader2718Pawn");
        _pawn = _pawnGo.AddComponent<PlayerController>();
        ControllerPacketServices.Bind(player: _pawn);

        SetField(_loader, "_worldStreaming", true);
        SetField(_loader, "_streamingBusy", false);
        SetField(_loader, "_lastMissingStandingTile", null);
        GetLoadedTiles().Clear();
    }

    [TearDown]
    public void TearDown()
    {
        ControllerPacketServices.Bind(player: _previousPlayer);
        if (_loaderGo != null)
            Object.DestroyImmediate(_loaderGo);
        if (_pawnGo != null)
            Object.DestroyImmediate(_pawnGo);
        WorldTransitionOverlay.ResetForEditModeTests();
        L2ZoneRender.ResetForEditModeTests();
        StudioListenerLifecycle.ResetForEditModeTests();
        AudioListenerLifecycle.ResetForEditModeTests();
    }

    [Test]
    public void Update_on_missing_standing_tile_logs_once_keeps_streaming_and_does_not_throw()
    {
        Assume.That(TileStreamingManifest.Contains(AuthoredTile), Is.True);
        Assume.That(TileStreamingManifest.Contains(MissingTile), Is.False);

        PlacePawnOnTile(MissingTile);
        SceneLoader2718EditModeTestHelpers.ExpectMissingStandingTileLogs(MissingTile);

        InvokeUpdate();
        Assert.IsTrue(GetBool(_loader, "_worldStreaming"));
        Assert.AreEqual(MissingTile, GetString(_loader, "_lastMissingStandingTile"));

        InvokeUpdate();
        InvokeUpdate();
        Assert.IsTrue(GetBool(_loader, "_worldStreaming"));
    }

    [Test]
    public void Update_leaving_missing_tile_clears_dedup_and_loads_authored_destination()
    {
        Assume.That(TileStreamingManifest.Contains(AuthoredTile), Is.True);
        Assume.That(TileStreamingManifest.Contains(MissingTile), Is.False);

        PlacePawnOnTile(MissingTile);
        SceneLoader2718EditModeTestHelpers.ExpectMissingStandingTileLogs(MissingTile);
        InvokeUpdate();

        PlacePawnOnTile(AuthoredTile);

        InvokeUpdate();
        Assert.IsNull(GetString(_loader, "_lastMissingStandingTile"));
        Assert.IsTrue(GetBool(_loader, "_streamingBusy"), "authored standing tile should start loading");
    }

    [Test]
    public void Update_returning_to_missing_tile_logs_again_after_authored_visit()
    {
        Assume.That(TileStreamingManifest.Contains(AuthoredTile), Is.True);
        Assume.That(TileStreamingManifest.Contains(MissingTile), Is.False);

        PlacePawnOnTile(MissingTile);
        SceneLoader2718EditModeTestHelpers.ExpectMissingStandingTileLogs(MissingTile);
        InvokeUpdate();

        PlacePawnOnTile(AuthoredTile);
        InvokeUpdate();
        Assert.IsNull(GetString(_loader, "_lastMissingStandingTile"));
        SetField(_loader, "_streamingBusy", false);

        PlacePawnOnTile(MissingTile);
        L2ZoneRender.ResetForEditModeTests();
        SceneLoader2718EditModeTestHelpers.ExpectMissingStandingTileLogs(MissingTile);
        InvokeUpdate();
        Assert.AreEqual(MissingTile, GetString(_loader, "_lastMissingStandingTile"));
    }

    [Test]
    public void Are_seamless_tiles_ready_waits_for_loadable_neighbor_then_keeps_in_client_gap_blocked()
    {
        Assume.That(TileStreamingManifest.Contains(MissingStandingNearAuthoredNeighbor), Is.False);
        Assume.That(InterludeClientMapCatalog.Contains(MissingStandingNearAuthoredNeighbor), Is.True);
        Assume.That(TileStreamingManifest.Contains(AuthoredNeighborOfMissingStanding), Is.True);

        Vector3 unityPos = TileEdgeUnityToward(
            MissingStandingNearAuthoredNeighbor,
            AuthoredNeighborOfMissingStanding);
        SetField(_loader, "_streamingBusy", false);
        HashSet<string> loaded = GetLoadedTiles();

        Assert.IsFalse(_loader.AreSeamlessTilesReadyAt(unityPos));

        loaded.Add(AuthoredNeighborOfMissingStanding);
        LogAssert.Expect(LogType.Error, MapTileLoadPolicy.Missing(MissingStandingNearAuthoredNeighbor).Message);
        Assert.IsFalse(_loader.AreSeamlessTilesReadyAt(unityPos));
    }

    [Test]
    public void Are_seamless_tiles_ready_void_standing_tile_skips_mesh_after_neighbor_loaded()
    {
        const string voidStanding = "10_10";
        const string authoredNeighbor = "16_24";
        Assume.That(TileStreamingManifest.Contains(voidStanding), Is.False);
        Assume.That(InterludeClientMapCatalog.Contains(voidStanding), Is.False);
        Assume.That(TileStreamingManifest.Contains(authoredNeighbor), Is.True);

        Vector3 unityPos = TileEdgeUnityToward(voidStanding, authoredNeighbor);
        SetField(_loader, "_streamingBusy", false);
        HashSet<string> loaded = GetLoadedTiles();

        Assert.IsFalse(_loader.AreSeamlessTilesReadyAt(unityPos));

        loaded.Add(authoredNeighbor);
        Assert.IsTrue(_loader.AreSeamlessTilesReadyAt(unityPos));
    }

    [Test]
    public void Are_seamless_tiles_ready_waits_while_streaming_busy()
    {
        Assume.That(TileStreamingManifest.Contains(AuthoredTile), Is.True);

        Vector3 unityPos = TileCenterUnity(AuthoredTile);
        SetField(_loader, "_streamingBusy", true);

        Assert.IsFalse(_loader.AreSeamlessTilesReadyAt(unityPos));
    }

    [Test]
    public void After_streaming_busy_clears_update_loads_authored_standing_tile()
    {
        Assume.That(TileStreamingManifest.Contains(AuthoredTile), Is.True);

        PlacePawnOnTile(AuthoredTile);
        SetField(_loader, "_streamingBusy", true);
        InvokeUpdate();
        Assert.IsTrue(GetBool(_loader, "_streamingBusy"), "Update must not start another load while busy");

        SetField(_loader, "_streamingBusy", false);
        InvokeUpdate();
        Assert.IsTrue(GetBool(_loader, "_streamingBusy"));
    }

    [Test]
    public void Cancel_active_world_load_clears_missing_standing_diagnostics()
    {
        SetField(_loader, "_lastMissingStandingTile", MissingTile);
        _loader.CancelActiveWorldLoad();
        Assert.IsNull(GetString(_loader, "_lastMissingStandingTile"));
    }

    static void PlacePawnOnTile(string tile, GameObject pawnGo)
    {
        pawnGo.transform.position = TileCenterUnity(tile);
    }

    void PlacePawnOnTile(string tile) => PlacePawnOnTile(tile, _pawnGo);

    void InvokeUpdate()
    {
        MethodInfo update = typeof(SceneLoader).GetMethod("Update", InstanceAny);
        Assert.IsNotNull(update);
        update.Invoke(_loader, null);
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

    static Vector3 TileEdgeUnityToward(string standingTile, string neighborTile)
    {
        ParseTile(standingTile, out int standX, out int standY);
        ParseTile(neighborTile, out int neighborX, out int neighborY);
        float fraction = 0.92f;
        float x = (standX - 20) * VectorUtils.SwTileSizeUu;
        float y = (standY - 18) * VectorUtils.SwTileSizeUu;
        if (neighborX > standX)
            x += VectorUtils.SwTileSizeUu * fraction;
        else if (neighborX < standX)
            x += VectorUtils.SwTileSizeUu * (1f - fraction);
        else
            x += VectorUtils.SwTileSizeUu * 0.5f;

        if (neighborY > standY)
            y += VectorUtils.SwTileSizeUu * fraction;
        else if (neighborY < standY)
            y += VectorUtils.SwTileSizeUu * (1f - fraction);
        else
            y += VectorUtils.SwTileSizeUu * 0.5f;

        return VectorUtils.ConvertPosToUnity(new Vector3(x, y, 0f));
    }

    static void ParseTile(string tile, out int tileX, out int tileY)
    {
        int sep = tile.IndexOf('_');
        tileX = int.Parse(tile.Substring(0, sep));
        tileY = int.Parse(tile.Substring(sep + 1));
    }

    HashSet<string> GetLoadedTiles() =>
        (HashSet<string>)GetField(_loader, "_loadedTiles");

    static object GetField(object target, string name) =>
        target.GetType().GetField(name, InstanceAny)?.GetValue(target);

    static void SetField(object target, string name, object value) =>
        target.GetType().GetField(name, InstanceAny)?.SetValue(target, value);

    static bool GetBool(object target, string name) => (bool)GetField(target, name);

    static string GetString(object target, string name) => (string)GetField(target, name);
}