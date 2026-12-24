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
        CancelActiveWorldLoad();
        CancelGameHudPreload();
        _worldStreaming = false;
        _streamingBusy = false;
        _loadedTiles.Clear();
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
        Manager.StartLoading();
        yield return LoadSceneAdditiveIfNeeded(_lobbyScene);
        BindTileScene(L2InterludeWorldTileCatalog.LobbyTileId, SceneManager.GetSceneByName(_lobbyScene));
        // Lobby.unr emitters (login moths, character-select torches) belong to the
        // scene, not to the login vista.
        OfficialWorldEmitterPlayback.EnsureEnv(L2LoginVista.EnvMap);
        // Present only after the baked lobby camera has switched on and its forest
        // renderers/materials have completed one frame. Otherwise the Menu UI is
        // shown over the unconfigured cyan camera while the additive scene loads.
        yield return null;
        LobbyBrokenMaterialHider.HideBrokenRenderers("after_l2_lobby");
        yield return new WaitForEndOfFrame();
        Manager.OnGameLaunched();
        if (_gameHudPreloadCoroutine == null)
            _gameHudPreloadCoroutine = StartCoroutine(PreloadGameSceneAfterLoginPresentation());
    }

    IEnumerator PreloadGameSceneAfterLoginPresentation()
    {
        yield return LoginOpeningPresentation.WaitUntilOpeningPresentationComplete();

        if (GameHudPreloadState == GameHudPreloadState.Complete
            || GameHudPreloadState == GameHudPreloadState.InProgress)
        {
            _gameHudPreloadCoroutine = null;
            yield break;
        }

        GameHudPreloadState = GameHudPreloadState.InProgress;
        try
        {
            IEnumerator preload = PreloadGameScene();
            while (true)
            {
                bool moved;
                try
                {
                    moved = preload.MoveNext();
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                    GameHudPreloadState = GameHudPreloadState.Failed;
                    yield break;
                }

                if (!moved)
                    break;
                yield return preload.Current;
            }

            GameHudPreloadState = GameHudPreloadState.Complete;
        }
        finally
        {
            if (GameHudPreloadState == GameHudPreloadState.InProgress)
                GameHudPreloadState = GameHudPreloadState.Failed;
            _gameHudPreloadCoroutine = null;
        }
    }

    private IEnumerator PreloadGameScene()
    {
        yield return LoadSceneAdditiveIfNeeded(_gameScene);
        // Hide world (incl. Main Camera) immediately so login SwitchCamera cannot
        // treat the gameplay camera as Camera.main during WaitGameUiBuilt.
        SetSceneRootsActive(_gameScene, false, true);
        yield return WaitGameUiBuilt();
        SetGameHudVisible(false);
        // Keep Menu active while lobby Instantiates run — parentless clones land in
        // the active scene; if Game were active they would survive Menu unload.
        Scene menu = SceneManager.GetSceneByName(_menuScene);
        if (menu.IsValid() && menu.isLoaded)
            SceneManager.SetActiveScene(menu);
    }
}
