using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;

public partial class SceneLoader
{
    void LogMissingStandingTileOnce(string tile)
    {
        if (string.IsNullOrEmpty(tile) || _lastMissingStandingTile == tile)
            return;

        _lastMissingStandingTile = tile;
        MapTileMissingException missing = MapTileLoadPolicy.Missing(tile);
        Debug.LogError(missing.Message);
    }

    void ResetMissingStandingTileDiagnostics()
    {
        _lastMissingStandingTile = null;
    }

    private static void AddTile(List<string> tiles, int tileX, int tileY)
    {
        string name = VectorUtils.FormatSwMapName(tileX, tileY);
        if (!tiles.Contains(name))
        {
            tiles.Add(name);
        }
    }

    private IEnumerator EventLoadSWMap(string tile)
    {
        _streamingBusy = true;
        // Debug.Log("EventLoadSWMap tile='" + tile + "'");
        Geodata geodata = WorldPacketServices.Geodata;
        if (geodata != null)
        {
            geodata.LoadMaps(new List<string> { tile });
        }

        yield return LoadSceneAdditiveIfNeeded(tile);
        NoteTileLoad(tile);
        if (_lastTilePresent)
            yield return ResnapActorsAfterTile(tile);
        _streamingBusy = false;
    }

    /// <summary>
    /// Mesh colliders join the physics scene a frame after the tile. NPCs that
    /// spawned on the geodata node (Gludin hangs ~0.5 m over the stone) drop then.
    /// </summary>
    IEnumerator ResnapActorsAfterTile(string tile)
    {
        MapTilePrefabTileLoadState loadState = _tileLoads.GetState(tile);
        var resnapContext = new MapTileActorResnapContext(
            callerTilePresent: true,
            prefabTileRootRegistered: _prefabTiles.ContainsKey(tile),
            loadedAsUnitySceneTile: _lastLoadedTileWasUnityScene);
        _lastTileResnapOutcome = MapTileActorResnapGate.Evaluate(loadState, resnapContext);
        if (_lastTileResnapOutcome != MapTileActorResnapOutcome.Completed)
        {
            if (_lastTileResnapOutcome == MapTileActorResnapOutcome.Failed)
            {
                FineageLog.Error(
                    FineageLogCategory.World,
                    "[TileLoad] ResnapActorsAfterTile blocked for tile '" + tile + "': instantiate failed.");
            }
            else if (_lastTileResnapOutcome == MapTileActorResnapOutcome.BlockedNotReady)
            {
                FineageLog.Warn(
                    FineageLogCategory.World,
                    "[TileLoad] ResnapActorsAfterTile skipped for tile '" + tile
                    + "' phase=" + loadState.CurrentPhase
                    + " prefabRoot=" + resnapContext.PrefabTileRootRegistered
                    + " sceneTile=" + resnapContext.LoadedAsUnitySceneTile);
            }

            yield break;
        }

        yield return null;
        yield return new WaitForFixedUpdate();
        World world = GameWorld;
        if (world != null)
            world.ResnapSpawnedActors();
    }

    private IEnumerator UnloadSWMap(string tile)
    {
        _streamingBusy = true;
        // Debug.Log("UnloadSWMap tile='" + tile + "'");
        if (_prefabTiles.ContainsKey(tile))
            DestroyPrefabTile(tile);

        // Deactivate immediately, then wait for the async unload. Returning while
        // the scene is still loaded made the next visit treat it as present and
        // leave the roots inactive.
        SetSceneRootsActive(tile, false);
        yield return UnloadSceneCompleted(tile);

        _loadedTiles.Remove(tile);
        L2EnvWorldLut.SetIntensityTiles(_loadedTiles);
        _streamingBusy = false;
    }

    void NoteTileLoad(string tile)
    {
        if (_lastTilePresent)
        {
            _loadedTiles.Add(tile);
            // The terrain sun grid is per tile; the atlas must know the set, not just the
            // tile under the player, or the neighbour visible across a seam goes dark.
            L2EnvWorldLut.SetIntensityTiles(_loadedTiles);
            return;
        }

        _worldStreaming = false;
        _streamingBusy = false;
        throw MapTileLoadPolicy.Missing(tile);
    }
}
