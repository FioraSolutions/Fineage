using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;

public partial class SceneLoader : MonoBehaviour
{
    Coroutine _swMapLoadCoroutine;

    public void LoadSWMap()
    {
        PlayerInfoInterlude playerInfo = ZoneCommands.LocalPlayerInfo;
        if (playerInfo.Identity == null)
        {
            Debug.LogError("LoadSWMap: no player xyz (PlayerInfo.Identity null) — loading UI will stick");
            return;
        }

        Vector3 l2Pos = playerInfo.Identity.GetL2jPos();
        if (_swMapLoadCoroutine != null)
            CancelActiveWorldLoad();
        _swMapLoadCoroutine = StartCoroutine(LoadSWMapRoutineTracked(l2Pos));
    }

    public void CancelActiveWorldLoad()
    {
        if (_swMapLoadCoroutine != null)
        {
            StopCoroutine(_swMapLoadCoroutine);
            _swMapLoadCoroutine = null;
        }

        if (_worldEntryFromCharSelectCoroutine != null)
        {
            StopCoroutine(_worldEntryFromCharSelectCoroutine);
            _worldEntryFromCharSelectCoroutine = null;
        }

        _worldStreaming = false;
        _streamingBusy = false;
        _activeRuntimeStreamingLoadId = 0;
        ResetMissingStandingTileDiagnostics();
        _tileLoads.ResetAllFailed();
        _lastWantedTilesForFailedReset = null;
        AppFlow.CancelActiveWorldEntry();
        WorldClock.ResetGameTimeSyncDiagnostics();
        if (WorldClientLoadState == WorldClientLoadState.LoadingTile
            || WorldClientLoadState == WorldClientLoadState.PreparingGameHud
            || WorldClientLoadState == WorldClientLoadState.ReadyForNetwork)
            WorldClientLoadState = WorldClientLoadState.Cancelled;

        Scene game = SceneManager.GetSceneByName(_gameScene);
        if (game.IsValid() && game.isLoaded && WorldClientLoadState != WorldClientLoadState.Complete)
            SceneManager.UnloadSceneAsync(_gameScene);

        WorldTransitionOverlay.Hide();
    }

    IEnumerator RunFlattenedCoroutine(IEnumerator root, Action<Exception> onUncaughtException)
    {
        var stack = new Stack<IEnumerator>();
        if (root != null)
            stack.Push(root);

        while (stack.Count > 0)
        {
            IEnumerator current = stack.Peek();
            bool moveNext;
            try
            {
                moveNext = current.MoveNext();
            }
            catch (Exception ex)
            {
                onUncaughtException?.Invoke(ex);
                yield break;
            }

            if (!moveNext)
            {
                stack.Pop();
                continue;
            }

            if (current.Current is IEnumerator nested)
            {
                stack.Push(nested);
                continue;
            }

            yield return current.Current;
        }
    }

    int BeginRuntimeStreamingLoad()
    {
        int loadId = _nextRuntimeStreamingLoadId++;
        _activeRuntimeStreamingLoadId = loadId;
        _streamingBusy = true;
        return loadId;
    }

    void EndRuntimeStreamingLoad(int loadId)
    {
        if (_activeRuntimeStreamingLoadId == loadId)
        {
            _streamingBusy = false;
            _activeRuntimeStreamingLoadId = 0;
        }
    }

    bool IsCurrentRuntimeStreamingLoad(int loadId) => _activeRuntimeStreamingLoadId == loadId;

    IEnumerator RunWorldLoadIterator(
        IEnumerator inner,
        int attempt,
        bool resetSwMapCoroutine,
        float tileLoadDeadline = 0f)
    {
        var stack = new Stack<IEnumerator>();
        stack.Push(inner);

        try
        {
            while (stack.Count > 0)
            {
                if (tileLoadDeadline > 0f
                    && WorldClientLoadState == WorldClientLoadState.LoadingTile
                    && Time.realtimeSinceStartup >= tileLoadDeadline)
                {
                    WorldClientLoadState = WorldClientLoadState.Failed;
                    if (attempt == 0 || AppFlow.IsWorldEntryAttemptCurrent(attempt))
                        FailWorldEntry("Could not load the world. Try again.", attempt);
                    yield break;
                }

                IEnumerator current = stack.Peek();
                bool moveNext;
                try
                {
                    moveNext = current.MoveNext();
                }
                catch (Exception ex)
                {
                    WorldClientLoadState = WorldClientLoadState.Failed;
                    Debug.LogException(ex);
                    if (attempt == 0 || AppFlow.IsWorldEntryAttemptCurrent(attempt))
                        FailWorldEntry("Could not load the world. Try again.", attempt);
                    yield break;
                }

                if (!moveNext)
                {
                    stack.Pop();
                    continue;
                }

                if (current.Current is IEnumerator nested)
                {
                    stack.Push(nested);
                    continue;
                }

                yield return current.Current;
            }

            Scene game = SceneManager.GetSceneByName(_gameScene);
            if ((attempt == 0 || AppFlow.IsWorldEntryAttemptCurrent(attempt))
                && WorldClientLoadState == WorldClientLoadState.LoadingTile
                && game.IsValid() && game.isLoaded)
            {
                WorldClientLoadState = WorldClientLoadState.Complete;
            }
        }
        finally
        {
            if (resetSwMapCoroutine)
                _swMapLoadCoroutine = null;
        }
    }

    IEnumerator LoadSWMapRoutineTracked(Vector3 l2Pos)
    {
        int attempt = AppFlow.CurrentWorldEntryAttemptId;
        WorldClientLoadState = WorldClientLoadState.LoadingTile;
        IEnumerator inner = LoadSWMapRoutine(l2Pos, attempt);
        yield return RunWorldLoadIterator(inner, attempt, resetSwMapCoroutine: true, tileLoadDeadline: 0f);
    }

    private IEnumerator LoadSWMapRoutine(Vector3 l2Pos, int attempt)
    {
        Scene gameScene = SceneManager.GetSceneByName(_gameScene);
        if (!gameScene.IsValid() || !gameScene.isLoaded)
        {
            if (attempt == 0)
            {
                yield return LoadGameSceneBeforeFrontEndUnload(0);
                yield return UnloadLobbyScenesAfterGameActive(0);
                gameScene = SceneManager.GetSceneByName(_gameScene);
            }

            if (!gameScene.IsValid() || !gameScene.isLoaded)
            {
                Debug.LogError(
                    "[SceneLoader] LoadSWMap: Game.unity is not loaded — world entry order violated.");
                yield break;
            }
        }

        if (!AppFlow.IsWorldEntryAttemptCurrent(attempt) && attempt != 0)
            yield break;

        _tileLoads.ResetAllFailed();
        ResetMissingStandingTileDiagnostics();

        SceneManager.SetActiveScene(gameScene);
        SetSceneRootsActive(_gameScene, true, true);
        EnsureGameplayCamera();

        Manager.OnWorldLoading();
        SetGameHudVisible(true);

        string tile = VectorUtils.GetSwMapName(l2Pos);
        L2ZoneRender.SetActiveMap(tile);
        FineageLog.Info(
            FineageLogCategory.World,
            "LoadSWMap tile='" + tile + "' xyz=(" + l2Pos.x + ", " + l2Pos.y + ", " + l2Pos.z + ")");

        Geodata geodata = WorldPacketServices.Geodata;
        if (geodata != null && CanLoadTile(tile))
            geodata.LoadMaps(new List<string> { tile });

        var entryLoadResult = new MapTileLoadAttemptResult[1] { MapTileLoadAttemptResult.None };
        if (CanLoadTile(tile))
        {
            yield return LoadSceneAdditiveIfNeeded(tile, MapTileLoadInvocation.WorldEntry, entryLoadResult);
            if (!AppFlow.IsWorldEntryAttemptCurrent(attempt) && attempt != 0)
                yield break;

            CompleteWorldEntryTileLoad(tile, entryLoadResult[0]);
            if (entryLoadResult[0].ContentPresent)
                yield return ResnapActorsAfterTile(tile, entryLoadResult[0]);
        }
        else
        {
            LogMissingStandingTileOnce(tile);
        }

        if (App.GameContainer != null)
        {
            NpcModelStore models = App.GameContainer.Resolve<NpcModelStore>();
            NpcgrpTable grps = App.GameContainer.Resolve<NpcgrpTable>();
            yield return NpcWorldEntryPreload.PreloadKnownlistMeshes(models, grps);
        }

        FinishLoadSWMap();
        EnsureGameplayCamera();
        WorldClock.EnsurePersistent();
        _worldStreaming = true;
        WorldTransitionOverlay.Hide();
        AppFlow.OnWorldSceneReady();
        WorldClock.NotifyWorldEnteredForGameTimeSync();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        StartCoroutine(WorldEnterDiagDelayed());
#endif
    }

    public IEnumerator WaitUntilActiveWorldLoadComplete()
    {
        while (_swMapLoadCoroutine != null || _worldEntryFromCharSelectCoroutine != null)
            yield return null;
    }
}