using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;

public partial class SceneLoader : MonoBehaviour
{
    void OnDestroy()
    {
        if (!ReferenceEquals(_instance, this))
            return;

        WorldEntryFailureDispatcher.PreSpawnFailure = null;
        CancelAllTileInstantiatePasses();
        foreach (KeyValuePair<string, GameObject> pair in _tileInFlightRoots)
        {
            if (pair.Value != null)
                UnityEngine.Object.Destroy(pair.Value);
        }

        _tileInFlightRoots.Clear();
    }

    private void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
            WorldEntryFailureDispatcher.PreSpawnFailure = ReportPreSpawnWorldEntryFailure;
            // Stay on Game.prefab — that root already has DontDestroyOnLoad.
            // Do not unparent into a second DDOL object (that leaked LoadingCamera).
            if (GetComponent<TeleportTransitionController>() == null)
                gameObject.AddComponent<TeleportTransitionController>();
        }
        else if (_instance != this)
        {
            Destroy(this);
        }
    }

    public void LoadMenu()
    {
        ActiveWorldClientTeardown.Run("load-menu", tearDownEntities: true);
        CancelActiveWorldLoad();
        AppFlow.EnterFrontEndLoading();
        WorldClock.ResetServerClockForNewSession();
        WorldClock.ResetGameTimeSyncDiagnostics();
        StorageNpc.getInstance().ClearKnownlist();
        _worldStreaming = false;
        _streamingBusy = false;
        _loadedTiles.Clear();
        ResetMissingStandingTileDiagnostics();
        L2EnvWorldLut.SetIntensityTiles(_loadedTiles);
        DestroyAllPrefabTiles();
        Manager.OnStartingGame();
        if (SceneManager.GetActiveScene().name != _menuScene)
        {
            SwitchScene(_menuScene, (AsyncOperation o) =>
            {
                StartCoroutine(LoadLobbyAndCacheGame());
            });
            return;
        }

        StartCoroutine(LoadLobbyAndCacheGame());
    }

    private IEnumerator LoadLobbyAndCacheGame()
    {
        WorldTransitionOverlay.Show();
        Manager.StartLoading();
        var lobbyLoadResult = new MapTileLoadAttemptResult[1] { MapTileLoadAttemptResult.None };
        yield return LoadSceneAdditiveIfNeeded(_lobbyScene, MapTileLoadInvocation.WorldEntry, lobbyLoadResult);
        BindTileScene(L2InterludeWorldTileCatalog.LobbyTileId, SceneManager.GetSceneByName(_lobbyScene));
        // Lobby.unr emitters (login moths, character-select torches) belong to the
        // scene, not to the login vista.
        OfficialWorldEmitterPlayback.EnsureEnv(L2LoginVista.EnvMap);
        // Present only after the baked lobby camera has switched on and its forest
        // renderers/materials have completed one frame. Otherwise the Menu UI is
        // shown over the unconfigured cyan camera while the additive scene loads.
        yield return null;
        LobbyBrokenMaterialHider.HideBrokenRenderers("after_l2_lobby");
        if (!Application.isBatchMode)
            yield return new WaitForEndOfFrame();
        AppFlow.MarkFrontEndSceneReady();
        yield return AppFlow.WaitUntilFrontEndRevealed();
        Manager.OnGameLaunched();
    }
}
