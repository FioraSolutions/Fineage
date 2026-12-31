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
        bool wasWorldEntryInProgress = AppFlow.IsWorldEntryInProgress;
        CancelPendingStartupTransitions();

        TeleportTransitionController transition = TeleportTransitionController.Instance;
        if (transition != null)
            transition.Abort();

        // Invalidate in-world client state before UI/scene transition so deferred
        // entity waits and spawn gates cannot apply after the socket is gone.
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

        if (wasWorldEntryInProgress)
        {
            _worldEntryRequested = false;
            if (TryScenes(out ISceneLoader scenes))
            {
                scenes.CancelActiveWorldLoad();
                scenes.ForceReloadFrontEndSingle();
            }
        }
        else if (_game.GameState > GameState.CHAR_CREATION)
        {
            MusicPacketServices.Music?.Clear();
            if (TryScenes(out ISceneLoader scenes))
            {
                scenes.CancelActiveWorldLoad();
                scenes.LoadMenu();
            }
        }
        else if (_game.GameState == GameState.IN_GAME)
        {
            _worldEntryRequested = false;
            if (TryScenes(out ISceneLoader scenes))
            {
                scenes.CancelActiveWorldLoad();
                scenes.ForceReloadFrontEndSingle();
            }
        }
        else if (_game.GameState > GameState.LOGIN_SCREEN && (NetSession.TryGetBound() == null || !NetSession.TryGetBound().IsLobbyConnected))
        {
            // Zone TCP dropping during char-select (failed Start) is not a login
            // disconnect. OnRelogin() would SwitchCamera("Login") and null the
            // lobby camera, so clicks no longer selected a character.
            OnRelogin();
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
