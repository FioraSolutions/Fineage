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
        int loadId = BeginRuntimeStreamingLoad();
        var resultSink = new MapTileLoadAttemptResult[1] { MapTileLoadAttemptResult.None };
        try
        {
            yield return RunFlattenedCoroutine(
                EventLoadSWMapWorker(tile, resultSink, loadId),
                ex =>
                {
                    if (IsCurrentRuntimeStreamingLoad(loadId))
                        RecordUnexpectedRuntimeTileLoadFailure(tile, ex);
                });
        }
        finally
        {
            EndRuntimeStreamingLoad(loadId);
        }
    }

    IEnumerator EventLoadSWMapWorker(string tile, MapTileLoadAttemptResult[] resultSink, int loadId)
    {
        if (!IsCurrentRuntimeStreamingLoad(loadId))
            yield break;

        Geodata geodata = WorldPacketServices.Geodata;
        if (geodata != null)
            geodata.LoadMaps(new List<string> { tile });

        yield return LoadSceneAdditiveIfNeeded(tile, MapTileLoadInvocation.RuntimeStreaming, resultSink);
        if (!IsCurrentRuntimeStreamingLoad(loadId))
            yield break;

        CompleteRuntimeTileLoad(tile, resultSink[0], loadId);
        if (resultSink[0].ContentPresent && IsCurrentRuntimeStreamingLoad(loadId))
            yield return ResnapActorsAfterTile(tile, resultSink[0]);
    }

    void CompleteRuntimeTileLoad(string tile, MapTileLoadAttemptResult result, int loadId)
    {
        if (!IsCurrentRuntimeStreamingLoad(loadId))
            return;

        if (result.IsCancelled || result.Outcome == MapTileLoadAttemptOutcome.None)
            return;

        if (result.ContentPresent)
        {
            _loadedTiles.Add(tile);
            L2EnvWorldLut.SetIntensityTiles(_loadedTiles);
            return;
        }

        if (!CanLoadTile(tile))
            return;

        if (result.Outcome != MapTileLoadAttemptOutcome.Failed)
            return;

        MapTilePrefabTileLoadState state = _tileLoads.GetState(tile);
        if (state.CurrentPhase == MapTilePrefabTileLoadState.Phase.Failed)
        {
            CleanupPartialRuntimeTileRoot(tile);
            return;
        }

        state.ForceFailed();
        string message = string.IsNullOrEmpty(result.FailureMessage)
            ? MapTileLoadPolicy.Missing(tile).Message
            : result.FailureMessage;
        Debug.LogError(message);
        CleanupPartialRuntimeTileRoot(tile);
    }

    void CompleteWorldEntryTileLoad(string tile, MapTileLoadAttemptResult result)
    {
        if (result.IsCancelled || result.Outcome == MapTileLoadAttemptOutcome.None)
            return;

        if (result.ContentPresent)
        {
            _loadedTiles.Add(tile);
            L2EnvWorldLut.SetIntensityTiles(_loadedTiles);
            return;
        }

        if (!CanLoadTile(tile))
            return;

        if (!string.IsNullOrEmpty(result.FailureMessage))
        {
            Debug.LogError(result.FailureMessage);
            throw new System.InvalidOperationException(result.FailureMessage);
        }

        throw MapTileLoadPolicy.Missing(tile);
    }

    void RecordUnexpectedRuntimeTileLoadFailure(string tile, Exception ex)
    {
        Debug.LogException(ex);
        if (!CanLoadTile(tile))
            return;

        MapTilePrefabTileLoadState state = _tileLoads.GetState(tile);
        if (state.CurrentPhase != MapTilePrefabTileLoadState.Phase.Failed
            && state.CurrentPhase != MapTilePrefabTileLoadState.Phase.Complete)
            state.ForceFailed();

        CleanupPartialRuntimeTileRoot(tile);
    }

    void CleanupPartialRuntimeTileRoot(string tile)
    {
        if (_tileInFlightRoots.TryGetValue(tile, out GameObject inFlight) && inFlight != null)
            UnityEngine.Object.Destroy(inFlight);
        _tileInFlightRoots.Remove(tile);
        if (_prefabTiles.TryGetValue(tile, out GameObject root) && root == null)
            _prefabTiles.Remove(tile);
    }

    void ResetFailedTilesForTeleportDestination(Vector3 destinationUnity)
    {
        Vector3 l2 = VectorUtils.ConvertPosUnityToL2j(destinationUnity);
        var wanted = new List<string>();
        AppendSeamlessWanted(l2, wanted);
        _tileLoads.ResetFailed(wanted);
    }

    static bool SeamlessWantedEquals(List<string> previous, List<string> current)
    {
        if (previous == null || previous.Count != current.Count)
            return false;
        for (int i = 0; i < current.Count; i++)
        {
            if (previous[i] != current[i])
                return false;
        }

        return true;
    }

    void RememberWantedTilesForFailedReset(List<string> wanted)
    {
        if (_lastWantedTilesForFailedReset == null)
            _lastWantedTilesForFailedReset = new List<string>();
        _lastWantedTilesForFailedReset.Clear();
        _lastWantedTilesForFailedReset.AddRange(wanted);
    }

    void ResetFailedOutsideWantedIfChanged(List<string> wanted)
    {
        if (SeamlessWantedEquals(_lastWantedTilesForFailedReset, wanted))
            return;
        _tileLoads.ResetFailedOutsideWanted(wanted);
        RememberWantedTilesForFailedReset(wanted);
    }

    /// <summary>
    /// Mesh colliders join the physics scene a frame after the tile. NPCs that
    /// spawned on the geodata node (Gludin hangs ~0.5 m over the stone) drop then.
    /// </summary>
    IEnumerator ResnapActorsAfterTile(string tile, MapTileLoadAttemptResult loadResult)
    {
        MapTilePrefabTileLoadState loadState = _tileLoads.GetState(tile);
        var resnapContext = new MapTileActorResnapContext(
            callerTilePresent: loadResult.ContentPresent,
            prefabTileRootRegistered: _prefabTiles.ContainsKey(tile),
            loadedAsUnitySceneTile: loadResult.LoadedAsUnitySceneTile);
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
        if (_prefabTiles.ContainsKey(tile))
            DestroyPrefabTile(tile);

        SetSceneRootsActive(tile, false);
        yield return UnloadSceneCompleted(tile);

        _loadedTiles.Remove(tile);
        L2EnvWorldLut.SetIntensityTiles(_loadedTiles);
        _streamingBusy = false;
    }
}