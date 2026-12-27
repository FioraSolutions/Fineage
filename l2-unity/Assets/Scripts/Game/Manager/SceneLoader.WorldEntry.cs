using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public partial class SceneLoader
{
    Coroutine _worldEntryFromCharSelectCoroutine;
    WorldEntryCharacter _pendingEntryCharacter;
    bool _preSpawnFailureCleanupDone;

    public WorldClientLoadState WorldClientLoadState { get; private set; } = WorldClientLoadState.NotStarted;

    public bool TryStartWorldEntryFromCharSelect(WorldEntryCharacter character)
    {
        if (_worldEntryFromCharSelectCoroutine != null)
            return false;

        _preSpawnFailureCleanupDone = false;
        _pendingEntryCharacter = character;
        _worldEntryFromCharSelectCoroutine = StartCoroutine(WorldEntryFromCharSelectRoutine());
        return true;
    }

    public void ReportPreSpawnWorldEntryFailure(string message, CharSelectNetworkPhaseResult outcome)
    {
        int attempt = AppFlow.CurrentWorldEntryAttemptId;
        if (attempt == 0)
            return;
        CompletePreSpawnWorldEntryFailure(message, outcome, attempt);
    }

    public void BeginWorldEntryAfterSpawn()
    {
        if (_swMapLoadCoroutine != null)
            return;

        PlayerInfoInterlude playerInfo = ZoneCommands.LocalPlayerInfo;
        if (playerInfo.Identity == null)
        {
            Debug.LogError("BeginWorldEntryAfterSpawn: PlayerInfo.Identity null");
            FailAfterSpawnWorldEntry("Could not enter the world. Try again.", AppFlow.CurrentWorldEntryAttemptId);
            return;
        }

        _swMapLoadCoroutine = StartCoroutine(BeginWorldEntryAfterSpawnRoutine(playerInfo.Identity.GetL2jPos()));
    }

    IEnumerator BeginWorldEntryAfterSpawnRoutine(Vector3 l2Pos)
    {
        int attempt = AppFlow.CurrentWorldEntryAttemptId;
        WorldClientLoadState = WorldClientLoadState.LoadingTile;
        float tileDeadline = Time.realtimeSinceStartup + AppFlow.WorldTileLoadTimeoutSeconds;
        IEnumerator inner = BeginWorldEntryAfterSpawnSteps(l2Pos, attempt);
        yield return RunWorldLoadIterator(inner, attempt, resetSwMapCoroutine: true, tileDeadline);
    }

    IEnumerator BeginWorldEntryAfterSpawnSteps(Vector3 l2Pos, int attempt)
    {
        yield return UnloadLobbyScenesAfterGameActive(attempt);
        if (!AppFlow.IsWorldEntryAttemptCurrent(attempt) && attempt != 0)
            yield break;

        yield return LoadSWMapRoutine(l2Pos, attempt);
    }

    IEnumerator WorldEntryFromCharSelectRoutine()
    {
        int attempt = AppFlow.BeginWorldEntryAttempt();
        WorldClientLoadState = WorldClientLoadState.PreparingGameHud;
        WorldTransitionOverlay.Show();

        try
        {
            if (!LoginPresentationGate.IsWorldPhaseSettled)
                yield return LoginStartupRunner.WaitUntilWorldReady();

            if (!AppFlow.IsWorldEntryAttemptCurrent(attempt))
                yield break;

            if (LoginPresentationGate.HasStartupFailed)
            {
                FailWorldEntry(
                    LoginPresentationGate.StartupFailureReason
                    ?? "Startup failed before world entry.",
                    attempt);
                yield break;
            }

            if (!AppFlow.BeginWorldSceneLoad())
            {
                FailWorldEntry("Could not enter the world. Try again.", attempt);
                yield break;
            }

            float prepareDeadline = Time.realtimeSinceStartup + AppFlow.WorldScenePrepareTimeoutSeconds;
            yield return LoadGameSceneBeforeFrontEndUnload(attempt);
            if (!AppFlow.IsWorldEntryAttemptCurrent(attempt))
                yield break;

            bool hudReady = false;
            yield return WaitGameUiBuiltWithAttempt(attempt, prepareDeadline, result => hudReady = result);
            if (!hudReady)
            {
                FailWorldEntry("Game interface did not load in time. Try again.", attempt);
                yield break;
            }

            AppFlow.MarkWorldClientReadyForNetwork();
            WorldClientLoadState = WorldClientLoadState.ReadyForNetwork;

            HideFrontEndScenesKeepCharSelectUi(attempt);
            if (!AppFlow.IsWorldEntryAttemptCurrent(attempt))
                yield break;

            CharSelectWindow charSelect = LoginPacketServices.CharSelect;
            if (charSelect == null)
            {
                FailWorldEntry("Could not enter the world. Try again.", attempt);
                yield break;
            }

            charSelect.BeginNetworkEnterPhase();
            CharSelectNetworkPhase.Begin();
            NetSession session = NetSession.TryGetBound();
            if (session == null)
            {
                FailWorldEntry("Login connection lost.", attempt);
                yield break;
            }

            _ = session.SelectCharacter(
                _pendingEntryCharacter.Id,
                _pendingEntryCharacter.Name,
                _pendingEntryCharacter.Slot);

            Scene menu = SceneManager.GetSceneByName(_menuScene);
            WorldEntryHandoffDiagnostics.NotifySelectCharacterSent(
                menu.IsValid() && menu.isLoaded);

            yield return WaitForCharSelectNetworkPhase(attempt);
        }
        finally
        {
            _worldEntryFromCharSelectCoroutine = null;
        }
    }

    IEnumerator WaitForCharSelectNetworkPhase(int attempt)
    {
        float start = Time.realtimeSinceStartup;
        while (CharSelectNetworkPhase.Result == CharSelectNetworkPhaseResult.InProgress)
        {
            if (!AppFlow.IsWorldEntryAttemptCurrent(attempt))
            {
                CharSelectNetworkPhase.MarkCancelled();
                CompletePreSpawnWorldEntryFailure(
                    "Could not enter the world. Try again.",
                    CharSelectNetworkPhaseResult.Cancelled,
                    attempt);
                yield break;
            }

            if (CharSelectNetworkPhase.HasTimedOut(Time.realtimeSinceStartup - start, stillEntering: true))
            {
                CharSelectNetworkPhase.MarkTimedOut();
                CompletePreSpawnWorldEntryFailure(
                    CharSelectNetworkPhase.FailureMessage,
                    CharSelectNetworkPhaseResult.TimedOut,
                    attempt);
                yield break;
            }

            yield return null;
        }
    }

    IEnumerator LoadGameSceneBeforeFrontEndUnload(int attempt)
    {
        var gameSceneLoadResult = new MapTileLoadAttemptResult[1] { MapTileLoadAttemptResult.None };
        yield return LoadSceneAdditiveIfNeeded(_gameScene, MapTileLoadInvocation.WorldEntry, gameSceneLoadResult);
        if (!AppFlow.IsWorldEntryAttemptCurrent(attempt))
            yield break;

        ClientPresentationLighting.LeaveLoginAndCastle();

        Scene game = SceneManager.GetSceneByName(_gameScene);
        if (game.IsValid() && game.isLoaded)
            SceneManager.SetActiveScene(game);

        SetSceneRootsActive(_gameScene, true, true);
        ClientPresentationLighting.EnterWorld();
    }

    IEnumerator UnloadLobbyScenesAfterGameActive(int attempt)
    {
        yield return UnloadLobbyScenesRoutine(attempt);
    }

    void FailWorldEntry(string message, int attempt)
    {
        if (WorldClientLoadState == WorldClientLoadState.LoadingTile
            || WorldClientLoadState == WorldClientLoadState.Complete)
        {
            FailAfterSpawnWorldEntry(message, attempt);
            return;
        }

        CompletePreSpawnWorldEntryFailure(message, CharSelectNetworkPhaseResult.Failed, attempt);
    }

    void CompletePreSpawnWorldEntryFailure(
        string message,
        CharSelectNetworkPhaseResult outcome,
        int attempt)
    {
        if (_preSpawnFailureCleanupDone)
            return;
        if (attempt != 0 && !AppFlow.IsWorldEntryAttemptCurrent(attempt)
            && outcome != CharSelectNetworkPhaseResult.Cancelled)
            return;

        _preSpawnFailureCleanupDone = true;
        _worldEntryFromCharSelectCoroutine = null;
        WorldClientLoadState = WorldClientLoadState.Failed;

        if (attempt != 0)
            AppFlow.CancelWorldEntryAttempt(attempt);
        else
            AppFlow.CancelActiveWorldEntry();
        WorldClock.ResetGameTimeSyncDiagnostics();

        GameManager manager = Manager;
        if (manager != null && manager.GameState == GameState.IN_GAME)
            manager.GameState = GameState.CHAR_SELECT;

        NetSession session = NetSession.TryGetBound();
        session?.AbortZoneEnter();

        UnloadGameSceneIfLoadedForFailedEntry();

        Scene menu = SceneManager.GetSceneByName(_menuScene);
        bool menuLoaded = menu.IsValid() && menu.isLoaded;
        bool lobbyAlive = session != null && session.IsLobbyConnected;

        if (menuLoaded && lobbyAlive)
        {
            SetSceneRootsActive(_lobbyScene, true);
            SetSceneRootsActive(_menuScene, true);
            WorldTransitionOverlay.Hide();
            EnsureFrontEndActiveSceneBeforeLobbyLighting();
            ClientPresentationLighting.ReturnToCastleAfterFailedWorldEntry();
            LoginPacketServices.CharSelect?.NotifyEnterWorldFailed(message);
            return;
        }

        WorldTransitionOverlay.Hide();
        LoginPacketServices.CharSelect?.NotifyEnterWorldFailed(message);
        GameManager.DisconnectZoneSession();
        ForceReloadFrontEndSingle();
    }

    void FailAfterSpawnWorldEntry(string message, int attempt)
    {
        if (attempt != 0 && !AppFlow.IsWorldEntryAttemptCurrent(attempt))
            return;

        WorldClientLoadState = WorldClientLoadState.Failed;
        if (attempt != 0)
            AppFlow.CancelWorldEntryAttempt(attempt);
        else
            AppFlow.CancelActiveWorldEntry();
        WorldClock.ResetGameTimeSyncDiagnostics();

        GameManager manager = Manager;
        if (manager != null && manager.GameState == GameState.IN_GAME)
            manager.GameState = GameState.CHAR_SELECT;

        GameManager.DisconnectZoneSession();
        WorldTransitionOverlay.Hide();
        ForceReloadFrontEndSingle();
        LoginPacketServices.CharSelect?.NotifyEnterWorldFailed(message);
    }

    void EnsureFrontEndActiveSceneBeforeLobbyLighting()
    {
        Scene game = SceneManager.GetSceneByName(_gameScene);
        Scene menu = SceneManager.GetSceneByName(_menuScene);
        if (!game.IsValid() || !game.isLoaded || SceneManager.GetActiveScene() != game)
            return;
        if (!menu.IsValid() || !menu.isLoaded)
        {
            Debug.LogError(
                "[SceneLoader] Game is still active but Menu is not loaded; "
                + "castle lighting may touch the wrong RenderSettings.");
            return;
        }

        SceneManager.SetActiveScene(menu);
    }

    void UnloadGameSceneIfLoadedForFailedEntry()
    {
        Scene game = SceneManager.GetSceneByName(_gameScene);
        if (!game.IsValid() || !game.isLoaded)
            return;

        if (SceneManager.sceneCount <= 1)
        {
            Debug.LogWarning(
                "[SceneLoader] FailWorldEntry: cannot unload sole Game scene without front-end.");
            return;
        }

        SceneManager.UnloadSceneAsync(_gameScene);
    }

    public void ForceReloadFrontEndSingle()
    {
        CancelActiveWorldLoad();
        AppFlow.EnterFrontEndLoading();
        AppFlow.CancelActiveWorldEntry();
        WorldClock.ResetServerClockForNewSession();
        WorldClientLoadState = WorldClientLoadState.NotStarted;
        _preSpawnFailureCleanupDone = false;
        StorageNpc.getInstance().ClearKnownlist();
        WorldTransitionOverlay.Hide();

        Scene menu = SceneManager.GetSceneByName(_menuScene);
        if (menu.IsValid() && menu.isLoaded && SceneManager.sceneCount == 1)
        {
            SetSceneRootsActive(_menuScene, true);
            StartCoroutine(LoadLobbyAndCacheGame());
            return;
        }

        if (SceneManager.GetActiveScene().name != _menuScene)
        {
            SwitchScene(_menuScene, _ => StartCoroutine(LoadLobbyAndCacheGame()));
            return;
        }

        StartCoroutine(LoadLobbyAndCacheGame());
    }
}