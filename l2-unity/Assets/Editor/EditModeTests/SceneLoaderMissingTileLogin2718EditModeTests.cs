using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>
/// #2718: world entry on a catalog-missing tile must finish login and keep streaming alive.
/// </summary>
public sealed class SceneLoaderMissingTileLogin2718EditModeTests
{
    const string MissingTile = "99_99";
    const string AuthoredTile = "22_22";
    const string GameScene = "Game";

    const BindingFlags InstanceAny = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    GameObject _host;
    SceneLoader _loader;
    GameObject _pawnGo;
    GameManager _previousManager;
    PlayerController _previousPlayer;

    [SetUp]
    public void SetUp()
    {
        WorldTransitionOverlay.ResetForEditModeTests();
        L2ZoneRender.ResetForEditModeTests();
        _previousManager = GamePacketServices.Manager;
        _previousPlayer = ControllerPacketServices.Player;
    }

    [TearDown]
    public void TearDown()
    {
        GamePacketServices.Bind(manager: _previousManager);
        if (_previousPlayer != null)
            ControllerPacketServices.Bind(player: _previousPlayer);

        if (_pawnGo != null)
            Object.DestroyImmediate(_pawnGo);
        if (_host != null)
            Object.DestroyImmediate(_host);

        Scene game = SceneManager.GetSceneByName(GameScene);
        if (game.IsValid() && game.isLoaded)
            SceneManager.UnloadSceneAsync(game);

        WorldTransitionOverlay.ResetForEditModeTests();
        L2ZoneRender.ResetForEditModeTests();
    }

    [UnityTest]
    public IEnumerator Login_on_missing_tile_then_authored_teleport_enables_streaming_and_loads_tile()
    {
        Assume.That(TileStreamingManifest.Contains(AuthoredTile), Is.True);
        Assume.That(TileStreamingManifest.Contains(MissingTile), Is.False);
        if (!Application.CanStreamedLevelBeLoaded(GameScene))
        {
            Assert.Inconclusive("Game scene is not in the build settings for this test run.");
            yield break;
        }

        WorldTransitionOverlay.Show();
        Assert.IsTrue(WorldTransitionOverlay.IsVisible);

        _host = new GameObject("SceneLoaderMissingLogin2718");
        _loader = _host.AddComponent<SceneLoader>();
        GameManager manager = _host.AddComponent<GameManager>();
        var lobby = new LobbyFlowController();
        SetField(manager, "_lobbyFlow", lobby);
        lobby.Attach(manager);
        GamePacketServices.Bind(manager: manager);

        SetField(_loader, "_lastTilePresent", true);

        AsyncOperation loadGame = SceneManager.LoadSceneAsync(GameScene, LoadSceneMode.Additive);
        while (!loadGame.isDone)
            yield return null;

        Scene game = SceneManager.GetSceneByName(GameScene);
        Assert.IsTrue(game.IsValid() && game.isLoaded);
        SceneManager.SetActiveScene(game);

        Vector3 l2Missing = TileCenterL2(MissingTile);
        MethodInfo loadRoutine = typeof(SceneLoader).GetMethod("LoadSWMapRoutine", InstanceAny);
        Assert.IsNotNull(loadRoutine);
        IEnumerator routine = (IEnumerator)loadRoutine.Invoke(_loader, new object[] { l2Missing, 0 });

        LogAssert.Expect(LogType.Error, ZoneFogMissingTileRegex());
        LogAssert.Expect(LogType.Error, MissingTileRegex());
        yield return FlattenAndStep(routine);

        Assert.IsTrue(GetBool(_loader, "_worldStreaming"));
        Assert.IsFalse(GetBool(_loader, "_lastTilePresent"));
        Assert.IsFalse(WorldTransitionOverlay.IsVisible);

        _pawnGo = new GameObject("SceneLoaderMissingLogin2718Pawn");
        _pawnGo.AddComponent<PlayerController>();
        ControllerPacketServices.Bind(player: _pawnGo.GetComponent<PlayerController>());
        _pawnGo.transform.position = TileCenterUnity(AuthoredTile);
        SetField(_loader, "_streamingBusy", false);

        typeof(SceneLoader).GetMethod("Update", InstanceAny).Invoke(_loader, null);
        Assert.IsTrue(
            GetBool(_loader, "_streamingBusy") || GetLoadedTiles().Contains(AuthoredTile),
            "streaming Update should start loading the authored destination tile after login on a missing tile");
    }

    [Test]
    public void Geodata_load_maps_does_not_throw_for_catalog_missing_tile()
    {
        var go = new GameObject("Geodata2718");
        Geodata geodata = go.AddComponent<Geodata>();
        try
        {
            Assert.DoesNotThrow(() => geodata.LoadMaps(new List<string> { MissingTile }));
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    static Vector3 TileCenterL2(string tile)
    {
        ParseTile(tile, out int tileX, out int tileY);
        float x = (tileX - 20) * VectorUtils.SwTileSizeUu + VectorUtils.SwTileSizeUu * 0.5f;
        float y = (tileY - 18) * VectorUtils.SwTileSizeUu + VectorUtils.SwTileSizeUu * 0.5f;
        return new Vector3(x, y, 0f);
    }

    static Vector3 TileCenterUnity(string tile) =>
        VectorUtils.ConvertPosToUnity(TileCenterL2(tile));

    static void ParseTile(string tile, out int tileX, out int tileY)
    {
        int sep = tile.IndexOf('_');
        tileX = int.Parse(tile.Substring(0, sep));
        tileY = int.Parse(tile.Substring(sep + 1));
    }

    static Regex MissingTileRegex() =>
        new Regex("Map tile '" + MissingTile + "' is missing\\.");

    static Regex ZoneFogMissingTileRegex() =>
        new Regex("\\[ZoneFog\\] map " + MissingTile + " missing");

    static IEnumerator FlattenAndStep(IEnumerator root)
    {
        IEnumerator flat = NestedCoroutineRunner.Flatten(root);
        while (flat.MoveNext())
        {
            object step = flat.Current;
            if (step is AsyncOperation async)
            {
                while (!async.isDone)
                    yield return null;
                continue;
            }

            if (step is ResourceRequest request)
            {
                while (!request.isDone)
                    yield return null;
                continue;
            }

            yield return step;
        }
    }

    HashSet<string> GetLoadedTiles() =>
        (HashSet<string>)GetField(_loader, "_loadedTiles");

    static object GetField(object target, string name) =>
        target.GetType().GetField(name, InstanceAny)?.GetValue(target);

    static void SetField(object target, string name, object value) =>
        target.GetType().GetField(name, InstanceAny)?.SetValue(target, value);

    static bool GetBool(object target, string name) => (bool)GetField(target, name);
}