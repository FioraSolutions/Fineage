using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>#2718: listed tile load failures must not disable global world streaming.</summary>
public sealed class SceneLoaderListedTileFailure2718EditModeTests
{
    const string FailedTile = "22_22";
    const string NextTile = "22_23";
    const string MissingStandingNearAuthoredNeighbor = "15_24";
    const string AuthoredNeighborOfMissingStanding = "16_24";
    const string GameScenePath = "Assets/Resources/Scenes/Game.unity";
    const string FailureMessage = "[EditMode] forced runtime tile load failure for 22_22";

    const BindingFlags InstanceAny = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    GameObject _loaderGo;
    GameObject _pawnGo;
    SceneLoader _loader;
    PlayerController _previousPlayer;
    Scene _openedGameScene;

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
        SceneLoader2718EditModeTestHelpers.PerformPostUnityTestCleanup(GameScenePath, _loader);
        ControllerPacketServices.Bind(player: _previousPlayer);
        if (_openedGameScene.IsValid() && _openedGameScene.isLoaded)
            EditorSceneManager.CloseScene(_openedGameScene, removeScene: true);
        _openedGameScene = default;
        if (_loaderGo != null)
            Object.DestroyImmediate(_loaderGo);
        if (_pawnGo != null)
            Object.DestroyImmediate(_pawnGo);
        WorldTransitionOverlay.ResetForEditModeTests();
        L2ZoneRender.ResetForEditModeTests();
        StudioListenerLifecycle.ResetForEditModeTests();
        AudioListenerLifecycle.ResetForEditModeTests();
    }

    [UnityTearDown]
    public IEnumerator UnityTearDown()
    {
        SceneLoader2718EditModeTestHelpers.PerformPostUnityTestCleanup(GameScenePath, _loader);
        _openedGameScene = default;
        yield return null;
    }

    [UnityTest]
    public IEnumerator Event_load_sw_map_listed_failure_logs_once_keeps_streaming_and_loads_next_tile()
    {
        Assume.That(TileStreamingManifest.Contains(FailedTile), Is.True);
        Assume.That(TileStreamingManifest.Contains(NextTile), Is.True);
        OpenGameScene();

        var logCollector = new SceneLoader2718EditModeTestHelpers.CapturedLogCollector();
        logCollector.Start();
        try
        {
            MapTileStreamingEditModeTestHooks.ForceRuntimeTileLoadFailure(FailedTile, FailureMessage);
            LogAssert.Expect(LogType.Error, FailureMessage);

            yield return RunEventLoadSwMap(FailedTile);

            Assert.IsTrue(GetBool(_loader, "_worldStreaming"));
            Assert.IsFalse(GetBool(_loader, "_streamingBusy"));
            Assert.AreEqual(
                MapTilePrefabTileLoadState.Phase.Failed,
                _loader.TileLoads.GetState(FailedTile).CurrentPhase);
            Assert.IsFalse(GetLoadedTiles().Contains(FailedTile));

            MapTileStreamingEditModeTestHooks.Reset();

            bool priorIgnore = LogAssert.ignoreFailingMessages;
            LogAssert.ignoreFailingMessages = true;
            try
            {
                yield return RunEventLoadSwMap(NextTile);
            }
            finally
            {
                LogAssert.ignoreFailingMessages = priorIgnore;
            }

            Assert.IsFalse(GetBool(_loader, "_streamingBusy"));
            Assert.IsTrue(GetLoadedTiles().Contains(NextTile));

            logCollector.AssertBrokenTileErrorOnceAndOnlyDecoMissingOtherwise(FailureMessage);
        }
        finally
        {
            logCollector.Stop();
        }
    }

    [UnityTest]
    public IEnumerator Event_load_sw_map_missing_terrain_prefab_fails_through_instantiate_path()
    {
        Assume.That(TileStreamingManifest.Contains(FailedTile), Is.True);
        OpenGameScene();
        MapTileStreamingEditModeTestHooks.ForceTerrainPrefabMissing(FailedTile);
        LogAssert.Expect(LogType.Error, new Regex("Map tile '" + Regex.Escape(FailedTile) + "' is missing\\."));
        yield return RunEventLoadSwMap(FailedTile);
        Assert.AreEqual(MapTilePrefabTileLoadState.Phase.Failed, _loader.TileLoads.GetState(FailedTile).CurrentPhase);
        Assert.IsFalse(GetBool(_loader, "_streamingBusy"));
        Assert.IsTrue(GetBool(_loader, "_worldStreaming"));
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
    public void Are_seamless_tiles_ready_when_neighbor_tile_failed_on_in_client_standing_gap()
    {
        Assume.That(TileStreamingManifest.Contains(MissingStandingNearAuthoredNeighbor), Is.False);
        Assume.That(InterludeClientMapCatalog.Contains(MissingStandingNearAuthoredNeighbor), Is.True);
        Assume.That(TileStreamingManifest.Contains(AuthoredNeighborOfMissingStanding), Is.True);

        Vector3 unityPos = TileEdgeUnityToward(
            MissingStandingNearAuthoredNeighbor,
            AuthoredNeighborOfMissingStanding);
        _loader.TileLoads.GetState(AuthoredNeighborOfMissingStanding).ForceFailed();
        LogAssert.Expect(LogType.Error, MapTileLoadPolicy.Missing(MissingStandingNearAuthoredNeighbor).Message);
        Assert.IsFalse(_loader.AreSeamlessTilesReadyAt(unityPos));
    }

    [UnityTest]
    public IEnumerator Leaving_area_resets_failed_tile_and_allows_load()
    {
        Assume.That(TileStreamingManifest.Contains(FailedTile), Is.True);

        MapTileStreamingEditModeTestHooks.ForceRuntimeTileLoadFailure(FailedTile, FailureMessage);
        LogAssert.Expect(LogType.Error, FailureMessage);
        yield return RunEventLoadSwMap(FailedTile);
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

    [UnityTest]
    public IEnumerator Interrupted_runtime_tile_load_releases_busy_for_next_tile()
    {
        Assume.That(TileStreamingManifest.Contains(NextTile), Is.True);
        OpenGameScene();

        MethodInfo eventLoad = typeof(SceneLoader).GetMethod("EventLoadSWMap", InstanceAny);
        Assert.IsNotNull(eventLoad);
        IEnumerator routine = (IEnumerator)eventLoad.Invoke(_loader, new object[] { NextTile });
        var run = new EditModeUnityCoroutineRunner.Run();
        yield return SceneLoader2718EditModeTestHelpers.AdvanceCoroutineForFrameYields(
            routine,
            run,
            maxFrameYields: 3,
            nameof(SceneLoader) + ".EventLoadSWMap",
            NextTile);

        Assert.IsFalse(run.IsFinished, "coroutine should still be running after partial advance");
        Assert.IsTrue(GetBool(_loader, "_streamingBusy"), "interrupted load should have marked streaming busy");

        SceneLoader2718EditModeTestHelpers.ResetAfterInterruptedCoroutine(_loader);

        yield return RunEventLoadSwMapAllowingInterludeDecoMissing(NextTile);
        Assert.IsFalse(GetBool(_loader, "_streamingBusy"));
        Assert.IsTrue(GetLoadedTiles().Contains(NextTile));
    }

    [UnityTest]
    public IEnumerator Unexpected_exception_clears_streaming_busy_and_allows_next_tile()
    {
        Assume.That(TileStreamingManifest.Contains(FailedTile), Is.True);
        Assume.That(TileStreamingManifest.Contains(NextTile), Is.True);
        OpenGameScene();

        MapTileStreamingEditModeTestHooks.ForceRuntimeTileLoadException(
            FailedTile,
            new System.InvalidOperationException("[EditMode] forced runtime tile exception"));
        LogAssert.Expect(LogType.Exception, new Regex("forced runtime tile exception"));

        yield return RunEventLoadSwMap(FailedTile);
        Assert.IsFalse(GetBool(_loader, "_streamingBusy"));
        Assert.IsTrue(GetBool(_loader, "_worldStreaming"));

        MapTileStreamingEditModeTestHooks.Reset();
        yield return RunEventLoadSwMapAllowingInterludeDecoMissing(NextTile);
        Assert.IsFalse(GetBool(_loader, "_streamingBusy"));
        Assert.IsTrue(GetLoadedTiles().Contains(NextTile));
    }

    [Test]
    public void Superseded_runtime_streaming_load_does_not_mark_failed_or_clear_newer_busy()
    {
        MethodInfo begin = typeof(SceneLoader).GetMethod("BeginRuntimeStreamingLoad", InstanceAny);
        MethodInfo end = typeof(SceneLoader).GetMethod("EndRuntimeStreamingLoad", InstanceAny);
        MethodInfo complete = typeof(SceneLoader).GetMethod("CompleteRuntimeTileLoad", InstanceAny);
        Assert.IsNotNull(begin);
        Assert.IsNotNull(end);
        Assert.IsNotNull(complete);

        int staleLoadId = (int)begin.Invoke(_loader, null);
        int activeLoadId = (int)begin.Invoke(_loader, null);
        Assert.IsTrue(GetBool(_loader, "_streamingBusy"));

        var staleResult = new MapTileLoadAttemptResult[1]
        {
            MapTileLoadAttemptResult.Failed("stale completion must be ignored")
        };
        complete.Invoke(_loader, new object[] { FailedTile, staleResult[0], staleLoadId });
        Assert.AreEqual(MapTilePrefabTileLoadState.Phase.Idle, _loader.TileLoads.GetState(FailedTile).CurrentPhase);

        end.Invoke(_loader, new object[] { staleLoadId });
        Assert.IsTrue(GetBool(_loader, "_streamingBusy"), "newer load must keep streaming busy");

        end.Invoke(_loader, new object[] { activeLoadId });
        Assert.IsFalse(GetBool(_loader, "_streamingBusy"));
    }

    [Test]
    public void Cancelled_runtime_result_does_not_mark_tile_failed()
    {
        MethodInfo begin = typeof(SceneLoader).GetMethod("BeginRuntimeStreamingLoad", InstanceAny);
        MethodInfo end = typeof(SceneLoader).GetMethod("EndRuntimeStreamingLoad", InstanceAny);
        MethodInfo complete = typeof(SceneLoader).GetMethod("CompleteRuntimeTileLoad", InstanceAny);

        int loadId = (int)begin.Invoke(_loader, null);
        complete.Invoke(
            _loader,
            new object[] { FailedTile, MapTileLoadAttemptResult.Cancelled, loadId });
        end.Invoke(_loader, new object[] { loadId });

        Assert.AreNotEqual(MapTilePrefabTileLoadState.Phase.Failed, _loader.TileLoads.GetState(FailedTile).CurrentPhase);
    }

    [UnityTest]
    public IEnumerator Login_on_listed_broken_tile_fails_world_entry_then_next_login_succeeds()
    {
        Assume.That(TileStreamingManifest.Contains(FailedTile), Is.True);
        Assume.That(TileStreamingManifest.Contains(NextTile), Is.True);

        MapTileStreamingEditModeTestHooks.ForceWorldEntryTileLoadFailure(FailedTile, FailureMessage);

        var host = new GameObject("SceneLoaderListedBrokenLogin2718");
        SceneLoader loader = host.AddComponent<SceneLoader>();
        GameManager manager = host.AddComponent<GameManager>();
        var lobby = new LobbyFlowController();
        SetField(manager, "_lobbyFlow", lobby);
        lobby.Attach(manager);
        GamePacketServices.Bind(manager: manager);

        SceneLoader2718EditModeTestHelpers.CloseAllAdditiveScenesAtPath(GameScenePath);
        var openedGameScene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Additive);

        try
        {
            Assert.IsTrue(
                openedGameScene.IsValid() && openedGameScene.isLoaded,
                "OpenScene(additive) failed for '" + GameScenePath + "'.");
            AssertSetActiveGameScene(openedGameScene);

            Vector3 l2Failed = TileCenterL2(FailedTile);
            MethodInfo loadTracked = typeof(SceneLoader).GetMethod("LoadSWMapRoutineTracked", InstanceAny);
            IEnumerator routine = (IEnumerator)loadTracked.Invoke(loader, new object[] { l2Failed });

            LogAssert.Expect(LogType.Error, FailureMessage);
            LogAssert.Expect(
                LogType.Exception,
                new Regex("InvalidOperationException: .*forced runtime tile load failure for 22_22"));
            LogAssert.Expect(
                LogType.Exception,
                new Regex(
                    "InvalidOperationException: This can only be used during play mode.*EditorSceneManager.CloseScene"));
            yield return loader.StartCoroutine(routine);

            Assert.IsFalse(GetBool(loader, "_worldStreaming"));
            Assert.IsFalse(WorldTransitionOverlay.IsVisible);
            Assert.IsFalse(AppFlow.IsWorldEntryInProgress);
            Assert.AreEqual(WorldClientLoadState.Failed, loader.WorldClientLoadState);

            MapTileStreamingEditModeTestHooks.Reset();
            AppFlow.CancelActiveWorldEntry();
            routine = (IEnumerator)loadTracked.Invoke(loader, new object[] { TileCenterL2(NextTile) });
            var nextRun = new EditModeUnityCoroutineRunner.Run();
            yield return SceneLoader2718EditModeTestHelpers.AdvanceCoroutineAllowingInterludeDecoMissingOnly(
                routine,
                nextRun,
                nameof(SceneLoader) + ".LoadSWMapRoutineTracked",
                NextTile);
            if (nextRun.MoveNextException != null)
                throw nextRun.MoveNextException;
            Assert.IsTrue(GetBool(loader, "_worldStreaming"));
            Assert.IsFalse(WorldTransitionOverlay.IsVisible);
        }
        finally
        {
            Object.DestroyImmediate(host);
            if (openedGameScene.IsValid() && openedGameScene.isLoaded)
                EditorSceneManager.CloseScene(openedGameScene, removeScene: true);
            SceneLoader2718EditModeTestHelpers.ResetSceneLoaderStaticState();
        }
    }

    void OpenGameScene()
    {
        if (_openedGameScene.IsValid() && _openedGameScene.isLoaded)
        {
            AssertSetActiveGameScene(_openedGameScene);
            return;
        }

        SceneLoader2718EditModeTestHelpers.CloseAllAdditiveScenesAtPath(GameScenePath);
        _openedGameScene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Additive);
        Assert.IsTrue(
            _openedGameScene.IsValid() && _openedGameScene.isLoaded,
            "OpenScene(additive) failed for '" + GameScenePath + "'.");
        AssertSetActiveGameScene(_openedGameScene);
    }

    static void AssertSetActiveGameScene(Scene gameScene)
    {
        Scene activeBefore = SceneManager.GetActiveScene();
        bool setActive = SceneManager.SetActiveScene(gameScene);
        Assert.IsTrue(
            setActive,
            "SetActiveScene failed for '"
                + GameScenePath
                + "'. target valid="
                + gameScene.IsValid()
                + " loaded="
                + gameScene.isLoaded
                + " name='"
                + gameScene.name
                + "' path='"
                + gameScene.path
                + "'; activeBefore='"
                + activeBefore.path
                + "' loadedSceneCount="
                + SceneManager.sceneCount);
    }

    IEnumerator RunEventLoadSwMap(string tile)
    {
        MethodInfo eventLoad = typeof(SceneLoader).GetMethod("EventLoadSWMap", InstanceAny);
        Assert.IsNotNull(eventLoad);
        IEnumerator routine = (IEnumerator)eventLoad.Invoke(_loader, new object[] { tile });
        yield return AdvanceSceneLoaderRoutine(routine, nameof(SceneLoader) + ".EventLoadSWMap", tile);
    }

    IEnumerator RunEventLoadSwMapAllowingInterludeDecoMissing(string tile)
    {
        MethodInfo eventLoad = typeof(SceneLoader).GetMethod("EventLoadSWMap", InstanceAny);
        Assert.IsNotNull(eventLoad);
        IEnumerator routine = (IEnumerator)eventLoad.Invoke(_loader, new object[] { tile });
        var run = new EditModeUnityCoroutineRunner.Run();
        yield return SceneLoader2718EditModeTestHelpers.AdvanceCoroutineAllowingInterludeDecoMissingOnly(
            routine,
            run,
            nameof(SceneLoader) + ".EventLoadSWMap",
            tile);
        if (run.MoveNextException != null)
            throw run.MoveNextException;
    }

    static IEnumerator AdvanceSceneLoaderRoutine(IEnumerator routine, string coroutineName, string tile)
    {
        var run = new EditModeUnityCoroutineRunner.Run();
        yield return SceneLoader2718EditModeTestHelpers.AdvanceCoroutine(routine, run, coroutineName, tile);
        if (run.MoveNextException != null)
            throw run.MoveNextException;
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

    HashSet<string> GetLoadedTiles() => (HashSet<string>)GetField(_loader, "_loadedTiles");

    static object GetField(object target, string name) =>
        target.GetType().GetField(name, InstanceAny)?.GetValue(target);

    static void SetField(object target, string name, object value) =>
        target.GetType().GetField(name, InstanceAny)?.SetValue(target, value);

    static bool GetBool(object target, string name) => (bool)GetField(target, name);
}