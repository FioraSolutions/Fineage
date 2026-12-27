using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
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
    }

    [Test]
    public void Update_on_missing_standing_tile_logs_once_keeps_streaming_and_does_not_throw()
    {
        Assume.That(TileStreamingManifest.Contains(AuthoredTile), Is.True);
        Assume.That(TileStreamingManifest.Contains(MissingTile), Is.False);

        PlacePawnOnTile(MissingTile);
        LogAssert.Expect(LogType.Error, MissingTileRegex());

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
        LogAssert.Expect(LogType.Error, MissingTileRegex());
        InvokeUpdate();

        PlacePawnOnTile(AuthoredTile);
        Assert.IsNull(GetString(_loader, "_lastMissingStandingTile"));

        InvokeUpdate();
        Assert.IsTrue(GetBool(_loader, "_streamingBusy"), "authored standing tile should start loading");
    }

    [Test]
    public void Update_returning_to_missing_tile_logs_again_after_authored_visit()
    {
        Assume.That(TileStreamingManifest.Contains(AuthoredTile), Is.True);
        Assume.That(TileStreamingManifest.Contains(MissingTile), Is.False);

        PlacePawnOnTile(MissingTile);
        LogAssert.Expect(LogType.Error, MissingTileRegex());
        InvokeUpdate();

        PlacePawnOnTile(AuthoredTile);
        InvokeUpdate();
        Assert.IsNull(GetString(_loader, "_lastMissingStandingTile"));

        PlacePawnOnTile(MissingTile);
        LogAssert.Expect(LogType.Error, MissingTileRegex());
        InvokeUpdate();
        Assert.AreEqual(MissingTile, GetString(_loader, "_lastMissingStandingTile"));
    }

    [Test]
    public void Are_seamless_tiles_ready_on_missing_standing_tile_does_not_wait_forever()
    {
        Assume.That(TileStreamingManifest.Contains(MissingTile), Is.False);

        Vector3 unityPos = TileCenterUnity(MissingTile);
        SetField(_loader, "_streamingBusy", false);

        bool ready = _loader.AreSeamlessTilesReadyAt(unityPos);
        Assert.IsTrue(ready);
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

    static Regex MissingTileRegex() =>
        new Regex("Map tile '" + MissingTile + "' is missing\\.");

    HashSet<string> GetLoadedTiles() =>
        (HashSet<string>)GetField(_loader, "_loadedTiles");

    static object GetField(object target, string name) =>
        target.GetType().GetField(name, InstanceAny)?.GetValue(target);

    static void SetField(object target, string name, object value) =>
        target.GetType().GetField(name, InstanceAny)?.SetValue(target, value);

    static bool GetBool(object target, string name) => (bool)GetField(target, name);

    static string GetString(object target, string name) => (string)GetField(target, name);
}