using System.Collections.Generic;
using UnityEngine;
using VContainer;

public sealed partial class LobbyFlowController
{
    public void OnWorldLoading()
    {
        MusicManager music = MusicPacketServices.Music;
        if (music != null)
        {
            music.Clear();
        }

        L2GameUI ui = GameUi;
        if (ui != null)
        {
            ui.StartLoading();
        }
        else
        {
            L2LoginUI loginUi = LoginUi;
            if (loginUi != null)
                loginUi.StartLoading();
        }
    }

    public void OnRelogin()
    {
        LobbyCharSelectEntryPresentation.InvalidateActiveEntry();
        CancelPendingStartupTransitions();
        _game.IsSwitchingServer = false;
        _game.WorldSpawnReady = false;
        _game.GameState = GameState.LOGIN_SCREEN;
        AppFlow.SyncFrontEndFromRelogin();
        WorldClock.ResetServerClockForNewSession();
        WorldClock.ResetGameTimeSyncDiagnostics();
        StorageNpc.getInstance().ClearKnownlist();

        WorldApplyPacketServices.WorldApply?.ClearAllExpectedSpawnState();
        ApplyServices.Status?.ClearAllSessionPending();
        SpawnFrameBudget.ClearAllCancelled();

        LoginCamera.SwitchCamera("Login");

        LoginUi.ShowLoginWindow();
    }

    public void OnDisconnect()
    {
        LobbyCharSelectEntryPresentation.InvalidateActiveEntry();
        GameState stateBefore = _game.GameState;
        bool wasWorldEntryInProgress = AppFlow.IsWorldEntryInProgress;
        bool wasInGameOrBeyondCharCreation = stateBefore > GameState.CHAR_CREATION;
        CancelPendingStartupTransitions();

        TeleportTransitionController transition = TeleportTransitionController.Instance;
        if (transition != null)
            transition.Abort();

        _game.WorldSpawnReady = false;
        World world = GameWorld;
        if (world != null)
        {
            world.CancelPendingNpcSpawns();
            world.CancelPendingEntityWaits();
        }

        WorldApplyPacketServices.WorldApply?.ClearAllExpectedSpawnState();
        ApplyServices.Status?.ClearAllSessionPending();
        SpawnFrameBudget.ClearAllCancelled();

        NetSession session = NetSession.TryGetBound();
        bool lobbyAlive = session != null && session.IsLobbyConnected;
        string disconnectLine = NetSession.ConsumePendingWorldSessionLostPlayerMessage();
        if (!string.IsNullOrWhiteSpace(disconnectLine))
            LoginPacketServices.CharSelect?.ShowLobbyStatus(disconnectLine);

        if (wasWorldEntryInProgress)
        {
            _worldEntryRequested = false;
            if (TryScenes(out ISceneLoader scenes))
            {
                scenes.CancelActiveWorldLoad();
                scenes.ForceReloadFrontEndSingle();
            }

            if (lobbyAlive)
                _game.GameState = GameState.CHAR_SELECT;
            else
                OnRelogin();
            return;
        }

        if (lobbyAlive)
        {
            _worldEntryRequested = false;
            _game.GameState = GameState.CHAR_SELECT;
            MusicPacketServices.Music?.Clear();
            if (TryScenes(out ISceneLoader scenes))
            {
                scenes.CancelActiveWorldLoad();
                if (wasInGameOrBeyondCharCreation)
                    scenes.LoadMenu();
            }
            return;
        }

        if (stateBefore > GameState.LOGIN_SCREEN && stateBefore <= GameState.CHAR_SELECT)
        {
            // Zone TCP dropping during char-select (failed Start) is not a login
            // disconnect. OnRelogin() would SwitchCamera("Login") and null the
            // lobby camera, so clicks no longer selected a character.
            OnRelogin();
            return;
        }

        OnRelogin();
        if (TryScenes(out ISceneLoader relogScenes))
        {
            relogScenes.CancelActiveWorldLoad();
            relogScenes.ForceReloadFrontEndSingle();
        }
    }

    public void OnGameserverSelected()
    {
    }

    public void OnStartingGame()
    {
    }

    public void OnGameLaunched()
    {
        LoginStartupLoadingOverlay.Hide();
        WorldTransitionOverlay.Hide();
        if (_game.GameState != GameState.IN_GAME)
        {
            // Menu presentation also ends the loading operation: loading a
            // cached Game scene must not leave its camera over the login.
            LoadingCameraPacketServices.Stop();
            return;
        }

        LoadingCameraPacketServices.Stop();
        L2LoginUI loginUi = LoginUi;
        if (loginUi == null)
            return;
        loginUi.StopLoading();
        loginUi.SetLoading(true);
    }
}
