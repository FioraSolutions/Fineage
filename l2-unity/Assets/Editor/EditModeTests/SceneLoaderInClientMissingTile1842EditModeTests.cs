using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Refs #1842: inClient map tiles missing from TileStreamingManifest must not read as teleport-ready.</summary>
public sealed class SceneLoaderInClientMissingTile1842EditModeTests
{
    const string PendingShipTile = "19_20";

    const BindingFlags InstanceAny = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    GameObject _loaderGo;
    SceneLoader _loader;

    [SetUp]
    public void SetUp()
    {
        _loaderGo = new GameObject("SceneLoader1842");
        _loader = _loaderGo.AddComponent<SceneLoader>();
        SetField(_loader, "_streamingBusy", false);
        GetLoadedTiles().Clear();
    }

    [TearDown]
    public void TearDown()
    {
        if (_loaderGo != null)
            Object.DestroyImmediate(_loaderGo);
    }

    [Test]
    public void Are_seamless_tiles_ready_at_in_client_tile_missing_from_streaming_catalog_logs_and_returns_false()
    {
        Assume.That(TileStreamingManifest.Contains(PendingShipTile), Is.False);
        Assume.That(InterludeClientMapCatalog.Contains(PendingShipTile), Is.True);

        Vector3 unityPos = TileCenterUnity(PendingShipTile);
        LogAssert.Expect(LogType.Error, MapTileLoadPolicy.Missing(PendingShipTile).Message);
        Assert.IsFalse(_loader.AreSeamlessTilesReadyAt(unityPos));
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

    HashSet<string> GetLoadedTiles() =>
        (HashSet<string>)typeof(SceneLoader)
            .GetField("_loadedTiles", InstanceAny)
            ?.GetValue(_loader);

    static void SetField(object target, string name, object value) =>
        target.GetType().GetField(name, InstanceAny)?.SetValue(target, value);
}