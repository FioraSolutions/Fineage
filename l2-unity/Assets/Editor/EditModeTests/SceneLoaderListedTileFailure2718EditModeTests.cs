using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>#2718: listed tile load failures must not disable global world streaming.</summary>
public sealed class SceneLoaderListedTileFailure2718EditModeTests
{
    const string FailedTile = "22_22";
    const string NextTile = "22_23";
    const string GameScenePath = "Assets/Resources/Scenes/Game.unity";
    const string FailureMessage = "[EditMode] forced runtime tile load failure for 22_22";

    const BindingFlags InstanceAny = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    GameObject _loaderGo;
    GameObject _pawnGo;
    SceneLoader _loader;
    PlayerController _previousPlayer;

    [SetUp]
    public void SetUp()
    {
        MapTileStreamingEditModeTestHooks.Reset();
        WorldTransitionOverlay.ResetForEditModeTests();
        L2ZoneRender.ResetForEditModeTests();
        StudioListenerLifecycle.ResetForEditModeTests();
        AudioListenerLifecycle.ResetForEditModeTests();
        _previousPlayer = ControllerPacketServices.Player;

        _loaderGo = new GameObject("SceneLoaderListedFailure2718");
        _loader = _loaderGo.AddComponent<SceneLoader>();
        _pawnGo = new GameObject("SceneLoaderListedFailure2718Pawn");
        _pawnGo.AddComponent<PlayerController>();
        ControllerPacketServices.Bind(player: _pawnGo.GetComponent<PlayerController>());

        SetField(_loader, "_worldStreaming", true);
        SetField(_loader, "_streamingBusy", false);
        GetLoadedTiles().Clear();
    }

    [TearDown]
    public void TearDown()
    {
        MapTileStreamingEditModeTestHooks.Reset();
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
    public void Event_load_sw_map_listed_failure_logs_once_keeps_streaming_and_loads_next_tile()
    {
        Assume.That(TileStreamingManifest.Contains(FailedTile), Is.True);
        Assume.That(TileStreamingManifest.Contains(NextTile), Is.True);

        MapTileStreamingEditModeTestHooks.ForceRuntimeTileLoadFailure(FailedTile, FailureMessage);
        LogAssert.Expect(LogType.Error, FailureMessage);

        RunEventLoadSwMap(FailedTile);

        Assert.IsTrue(GetBool(_loader, "_worldStreaming"));
        Assert.IsFalse(GetBool(_loader, "_streamingBusy"));
        Assert.AreEqual(MapTilePrefabTileLoadState.Phase.Failed, _loader.TileLoads.GetState(FailedTile).CurrentPhase);
        Assert.IsFalse(GetLoadedTiles().Contains(FailedTile));

        MapTileStreamingEditModeTestHooks.Reset();
        RunEventLoadSwMap(NextTile);
        Assert.IsFalse(GetBool(_loader, "_streamingBusy"));
    }

    [Test]
    public void Are_seamless_tiles_ready_when_standing_tile_failed()
    {
        Assume.That(TileStreamingManifest.Contains(FailedTile), Is.True);
        _loader.TileLoads.GetState(FailedTile).ForceFailed();
        Vector3 unityPos = TileCenterUnity(FailedTile);
        Assert.IsTrue(_loader.AreSeamlessTilesReadyAt(unityPos));
    }

    [Test]
    public void Are_seamless_tiles_ready_when_neighbor_tile_failed()
    {
        Assume.That(TileStreamingManifest.Contains(FailedTile), Is.True);
        Assume.That(TileStreamingManifest.Contains(NextTile), Is.True);

        Vector3 unityPos = TileEdgeUnityToward(FailedTile, NextTile);
        GetLoadedTiles().Add(FailedTile);
        _loader.TileLoads.GetState(NextTile).ForceFailed();

        Assert.IsTrue(_loader.AreSeamlessTilesReadyAt(unityPos));
    }

    [Test]
    public void Leaving_area_resets_failed_tile_and_allows_load()
    {
        Assume.That(TileStreamingManifest.Contains(FailedTile), Is.True);

        MapTileStreamingEditModeTestHooks.ForceRuntimeTileLoadFailure(FailedTile, FailureMessage);
        LogAssert.Expect(LogType.Error, FailureMessage);
        RunEventLoadSwMap(FailedTile);
        Assert.AreEqual(MapTilePrefabTileLoadState.Phase.Failed, _loader.TileLoads.GetState(FailedTile).CurrentPhase);

        PlacePawnOnTile(NextTile);
        InvokeUpdate();
        Assert.AreEqual(MapTilePrefabTileLoadState.Phase.Idle, _loader.TileLoads.GetState(FailedTile).CurrentPhase);

        MapTileStreamingEditModeTestHooks.Reset();
        PlacePawnOnTile(FailedTile);
        SetField(_loader, "_streamingBusy", false);
        InvokeUpdate();
        Assert.IsTrue(GetBool(_loader, "_streamingBusy"), "failed tile outside window should be eligible to load again");
    }

    [Test]
    public void Unexpected_exception_clears_streaming_busy_and_allows_next_tile()
    {
        Assume.That(TileStreamingManifest.Contains(FailedTile), Is.True);
        Assume.That(TileStreamingManifest.Contains(NextTile), Is.True);

        MapTileStreamingEditModeTestHooks.ForceRuntimeTileLoadException(
            FailedTile,
            new InvalidOperationException("[EditMode] forced runtime tile exception"));
        LogAssert.Expect(LogType.Exception, new Regex("forced runtime tile exception"));

        RunEventLoadSwMap(FailedTile);
        Assert.IsFalse(GetBool(_loader, "_streamingBusy"));
        Assert.IsTrue(GetBool(_loader, "_worldStreaming"));

        MapTileStreamingEditModeTestHooks.Reset();
        RunEventLoadSwMap(NextTile);
        Assert.IsFalse(GetBool(_loader, "_streamingBusy"));
    }

    [Test]
    public void Login_on_listed_broken_tile_fails_world_entry_then_next_login_succeeds()
    {
        Assume.That(TileStreamingManifest.Contains(FailedTile), Is.True);

        MapTileStreamingEditModeTestHooks.ForceWorldEntryTileLoadFailure(FailedTile, FailureMessage);

        var host = new GameObject("SceneLoaderListedBrokenLogin2718");
        SceneLoader loader = host.AddComponent<SceneLoader>();
        GameManager manager = host.AddComponent<GameManager>();
        var lobby = new LobbyFlowController();
        SetField(manager, "_lobbyFlow", lobby);
        lobby.Attach(manager);
        GamePacketServices.Bind(manager: manager);

        var openedGameScene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(
            GameScenePath,
            UnityEditor.SceneManagement.OpenSceneMode.Additive);

        try
        {
            Assert.IsTrue(openedGameScene.IsValid() && openedGameScene.isLoaded);
            Assert.IsTrue(UnityEngine.SceneManagement.SceneManager.SetActiveScene(openedGameScene));

            Vector3 l2Failed = TileCenterL2(FailedTile);
            MethodInfo loadTracked = typeof(SceneLoader).GetMethod("LoadSWMapRoutineTracked", InstanceAny);
            IEnumerator routine = (IEnumerator)loadTracked.Invoke(loader, new object[] { l2Failed });

            LogAssert.Expect(LogType.Error, FailureMessage);
            NestedCoroutineRunner.RunToEndSynchronously(routine);

            Assert.IsFalse(GetBool(loader, "_worldStreaming"));

            MapTileStreamingEditModeTestHooks.Reset();
            AppFlow.CancelActiveWorldEntry();
            routine = (IEnumerator)loadTracked.Invoke(loader, new object[] { TileCenterL2(NextTile) });
            NestedCoroutineRunner.RunToEndSynchronously(routine);
            Assert.IsTrue(GetBool(loader, "_worldStreaming"));
        }
        finally
        {
            Object.DestroyImmediate(host);
            if (openedGameScene.IsValid() && openedGameScene.isLoaded)
                UnityEditor.SceneManagement.EditorSceneManager.CloseScene(openedGameScene, removeScene: true);
        }
    }

    void RunEventLoadSwMap(string tile)
    {
        MethodInfo eventLoad = typeof(SceneLoader).GetMethod("EventLoadSWMap", InstanceAny);
        Assert.IsNotNull(eventLoad);
        IEnumerator routine = (IEnumerator)eventLoad.Invoke(_loader, new object[] { tile });
        NestedCoroutineRunner.RunToEndSynchronously(routine);
    }

    void InvokeUpdate()
    {
        MethodInfo update = typeof(SceneLoader).GetMethod("Update", InstanceAny);
        update.Invoke(_loader, null);
    }

    void PlacePawnOnTile(string tile) => _pawnGo.transform.position = TileCenterUnity(tile);

    static Vector3 TileCenterUnity(string tile) =>
        VectorUtils.ConvertPosToUnity(TileCenterL2(tile));

    static Vector3 TileCenterL2(string tile)
    {
        ParseTile(tile, out int tileX, out int tileY);
        float x = (tileX - 20) * VectorUtils.SwTileSizeUu + VectorUtils.SwTileSizeUu * 0.5f;
        float y = (tileY - 18) * VectorUtils.SwTileSizeUu + VectorUtils.SwTileSizeUu * 0.5f;
        return new Vector3(x, y, 0f);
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
        else
            x += VectorUtils.SwTileSizeUu * (1f - fraction);
        if (neighborY > standY)
            y += VectorUtils.SwTileSizeUu * fraction;
        else
            y += VectorUtils.SwTileSizeUu * (1f - fraction);
        return VectorUtils.ConvertPosToUnity(new Vector3(x, y, 0f));
    }

    static void ParseTile(string tile, out int tileX, out int tileY)
    {
        int sep = tile.IndexOf('_');
        tileX = int.Parse(tile.Substring(0, sep));
        tileY = int.Parse(tile.Substring(sep + 1));
    }

    HashSet<string> GetLoadedTiles() => (HashSet<string>)GetField(_loader, "_loadedTiles");

    static object GetField(object target, string name) =>
        target.GetType().GetField(name, InstanceAny)?.GetValue(target);

    static void SetField(object target, string name, object value) =>
        target.GetType().GetField(name, InstanceAny)?.SetValue(target, value);

    static bool GetBool(object target, string name) => (bool)GetField(target, name);
}