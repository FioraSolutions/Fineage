using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;

public partial class SceneLoader : MonoBehaviour
{
    Coroutine _swMapLoadCoroutine;

    public void CancelActiveWorldLoad()
    {
        if (_swMapLoadCoroutine == null)
            return;
        StopCoroutine(_swMapLoadCoroutine);
        _swMapLoadCoroutine = null;
        _worldStreaming = false;
        _streamingBusy = false;
        if (GameHudPreloadState == GameHudPreloadState.InProgress)
            GameHudPreloadState = GameHudPreloadState.NotStarted;
        AppFlow.CancelWorldSceneLoadRequest();
    }

    public void LoadSWMap()
    {
        PlayerInfoInterlude playerInfo = ZoneCommands.LocalPlayerInfo;
        if (playerInfo.Identity == null)
        {
            Debug.LogError("LoadSWMap: no player xyz (PlayerInfo.Identity null) — loading UI will stick");
            return;
        }

        Vector3 l2Pos = playerInfo.Identity.GetL2jPos();
        CancelActiveWorldLoad();
        _swMapLoadCoroutine = StartCoroutine(LoadSWMapRoutineTracked(l2Pos));
    }

    IEnumerator LoadSWMapRoutineTracked(Vector3 l2Pos)
    {
        AppFlow.BeginWorldSceneLoad();
        GameHudPreloadState = GameHudPreloadState.InProgress;
        yield return LoadSWMapRoutine(l2Pos);
        if (GameHudPreloadState == GameHudPreloadState.InProgress)
            GameHudPreloadState = GameHudPreloadState.Complete;
        _swMapLoadCoroutine = null;
    }

    private IEnumerator LoadSWMapRoutine(Vector3 l2Pos)
    {
        // Textbook: drop lobby island first. No Menu/l2_lobby overlap with world tile load.
        yield return UnloadLobbyScenesRoutine();

        if (!AppFlow.IsGameSceneLoadAllowed)
        {
            Debug.LogError(
                "[SceneLoader] LoadSWMap: Game.unity load is not allowed in AppFlow phase "
                + AppFlow.CurrentPhase);
            GameHudPreloadState = GameHudPreloadState.Failed;
            AppFlow.CancelWorldSceneLoadRequest();
            yield break;
        }

        yield return LoadSceneAdditiveIfNeeded(_gameScene);
        yield return WaitGameUiBuilt();
        SetSceneRootsActive(_gameScene, true, true);
        EnsureGameplayCamera();

        Scene game = SceneManager.GetSceneByName(_gameScene);
        if (game.IsValid() && game.isLoaded)
        {
            SceneManager.SetActiveScene(game);
        }

        Manager.OnWorldLoading();
        SetGameHudVisible(true);

        string tile = VectorUtils.GetSwMapName(l2Pos);
        L2ZoneRender.SetActiveMap(tile);
        FineageLog.Info(FineageLogCategory.World, "LoadSWMap tile='" + tile + "' xyz=(" + l2Pos.x + ", " + l2Pos.y + ", " + l2Pos.z + ")");

        Geodata geodata = WorldPacketServices.Geodata;
        if (geodata != null)
        {
            geodata.LoadMaps(new List<string> { tile });
        }

        yield return LoadSceneAdditiveIfNeeded(tile);
        NoteTileLoad(tile);
        if (_lastTilePresent)
            yield return ResnapActorsAfterTile(tile);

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
        AppFlow.OnWorldSceneReady();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        StartCoroutine(WorldEnterDiagDelayed());
#endif
    }

    public IEnumerator WaitUntilActiveWorldLoadComplete()
    {
        while (_swMapLoadCoroutine != null)
            yield return null;
    }
}
