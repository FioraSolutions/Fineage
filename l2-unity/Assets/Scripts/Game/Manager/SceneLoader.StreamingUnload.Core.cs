using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;

public partial class SceneLoader
{
    private static bool CanLoadTile(string tile)
    {
        return MapTileLoadPolicy.ShouldAttempt(
            tile,
            Application.CanStreamedLevelBeLoaded(tile),
            TileStreamingManifest.Contains(tile));
    }

    private IEnumerator LoadSceneAdditiveIfNeeded(
        string sceneName,
        MapTileLoadInvocation invocation,
        MapTileLoadAttemptResult[] resultSink)
    {
        if (resultSink == null || resultSink.Length == 0)
            throw new ArgumentException("resultSink is required");

        resultSink[0] = MapTileLoadAttemptResult.None;

#if UNITY_EDITOR
        if (MapTileStreamingEditModeTestHooks.TryConsume(
                invocation,
                sceneName,
                out string forcedMessage,
                out Exception forcedException))
        {
            if (forcedException != null)
                throw forcedException;
            string message = forcedMessage ?? MapTileLoadPolicy.Missing(sceneName).Message;
            resultSink[0] = MapTileLoadAttemptResult.Failed(message);
            yield break;
        }
#endif

        // Map tiles have one source: Resources/Data/Maps/{id}. There is no XX_YY scene.
        if (MapTileLoadPolicy.IsMapTileName(sceneName))
        {
            if (!_prefabTiles.ContainsKey(sceneName))
                yield return InstantiateMapTilePrefabsAsync(sceneName, invocation, resultSink);
            else
            {
                _tileLoads.GetState(sceneName).MarkReadyWithoutInstantiatePass();
                resultSink[0] = MapTileLoadAttemptResult.PresentPrefab;
            }

            if (_prefabTiles.ContainsKey(sceneName))
                resultSink[0] = MapTileLoadAttemptResult.PresentPrefab;
            else if (!resultSink[0].ContentPresent
                     && resultSink[0].Outcome != MapTileLoadAttemptOutcome.Cancelled
                     && resultSink[0].Outcome != MapTileLoadAttemptOutcome.Failed)
                resultSink[0] = MapTileLoadAttemptResult.Failed(MapTileLoadPolicy.Missing(sceneName).Message);

            yield break;
        }

        Scene existing = SceneManager.GetSceneByName(sceneName);
        if (existing.IsValid() && existing.isLoaded)
        {
            SetSceneRootsActive(sceneName, true);
            resultSink[0] = MapTileLoadAttemptResult.PresentUnityScene;
            yield break;
        }

        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            resultSink[0] = MapTileLoadAttemptResult.Failed(
                "Scene '" + sceneName + "' is not in Build Settings.");
            yield break;
        }

        AsyncOperation asyncLoad = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
        if (asyncLoad == null)
        {
            throw new MapTileMissingException(
                sceneName,
                "Assets/Resources/Scenes/" + sceneName + ".unity",
                MapTileLoadPolicy.Catalog);
        }

        int entryAttempt = AppFlow.CurrentWorldEntryAttemptId;
        while (!asyncLoad.isDone)
        {
            if (entryAttempt != 0 && !AppFlow.IsWorldEntryAttemptCurrent(entryAttempt))
                yield break;
            yield return null;
        }
        SetSceneRootsActive(sceneName, true);
        resultSink[0] = MapTileLoadAttemptResult.PresentUnityScene;
    }
}
