using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public partial class SceneLoader
{
    Coroutine _worldEntryFromCharSelectCoroutine;
    WorldEntryCharacter _pendingEntryCharacter;

    public WorldClientLoadState WorldClientLoadState { get; private set; } = WorldClientLoadState.NotStarted;

    public bool TryStartWorldEntryFromCharSelect(WorldEntryCharacter character)
    {
        if (_worldEntryFromCharSelectCoroutine != null)
            return false;

        _pendingEntryCharacter = character;
        _worldEntryFromCharSelectCoroutine = StartCoroutine(WorldEntryFromCharSelectRoutine());
        return true;
    }

    public void BeginWorldEntryAfterSpawn()
    {
        if (_swMapLoadCoroutine != null)
            return;

        PlayerInfoInterlude playerInfo = ZoneCommands.LocalPlayerInfo;
        if (playerInfo.Identity == null)
        {
            Debug.LogError("BeginWorldEntryAfterSpawn: PlayerInfo.Identity null");
            FailWorldEntry("Could not enter the world. Try again.", AppFlow.CurrentWorldEntryAttemptId);
            return;
        }

        _swMapLoadCoroutine = StartCoroutine(BeginWorldEntryAfterSpawnRoutine(playerInfo.Identity.GetL2jPos()));
    }

    IEnumerator BeginWorldEntryAfterSpawnRoutine(Vector3 l2Pos)
    {
        int attempt = AppFlow.CurrentWorldEntryAttemptId;
        WorldClientLoadState = WorldClientLoadState.LoadingTile;
        IEnumerator inner = BeginWorldEntryAfterSpawnSteps(l2Pos, attempt);
        yield return RunWorldLoadIterator(inner, attempt, resetSwMapCoroutine: true);
    }

    IEnumerator BeginWorldEntryAfterSpawnSteps(Vector3 l2Pos, int attempt)
    {
        yield return UnloadLobbyScenesAfterGameActive(attempt);
        if (!AppFlow.IsWorldEntryAttemptCurrent(attempt) && attempt != 0)
            yield break;

        IEnumerator tile = LoadSWMapRoutine(l2Pos, attempt);
        while (tile.MoveNext())
            yield return tile.Current;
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
            NetSession session = NetSession.TryGetBound();
            if (session == null)
            {
                FailWorldEntry("Login connection lost.", attempt);
                yield break;
            }

            Scene menu = SceneManager.GetSceneByName(_menuScene);
            WorldEntryHandoffDiagnostics.NotifySelectCharacterSent(
                menu.IsValid() && menu.isLoaded);

            _ = session.SelectCharacter(
                _pendingEntryCharacter.Id,
                _pendingEntryCharacter.Name,
                _pendingEntryCharacter.Slot);

            yield return WaitForCharSelectNetworkPhase(attempt);
        }
        finally
        {
            if (AppFlow.CurrentWorldEntryAttemptId == attempt)
                _worldEntryFromCharSelectCoroutine = null;
        }
    }

    IEnumerator WaitForCharSelectNetworkPhase(int attempt)
    {
        CharSelectWindow charSelect = LoginPacketServices.CharSelect;
        float start = Time.realtimeSinceStartup;
        while (charSelect != null && charSelect.IsEnteringWorld)
        {
            if (!AppFlow.IsWorldEntryAttemptCurrent(attempt))
                yield break;

            if (CharSelectNetworkPhase.HasTimedOut(Time.realtimeSinceStartup - start, true))
            {
                FailWorldEntry("Could not enter the world. Try again.", attempt);
                yield break;
            }

            yield return null;
            charSelect = LoginPacketServices.CharSelect;
        }
    }

    IEnumerator LoadGameSceneBeforeFrontEndUnload(int attempt)
    {
        yield return LoadSceneAdditiveIfNeeded(_gameScene);
        if (!AppFlow.IsWorldEntryAttemptCurrent(attempt))
            yield break;

        Scene game = SceneManager.GetSceneByName(_gameScene);
        if (game.IsValid() && game.isLoaded)
            SceneManager.SetActiveScene(game);

        SetSceneRootsActive(_gameScene, true, true);
    }

    IEnumerator UnloadLobbyScenesAfterGameActive(int attempt)
    {
        yield return UnloadLobbyScenesRoutine(attempt);
    }

    void FailWorldEntry(string message, int attempt)
    {
        if (attempt != 0 && !AppFlow.IsWorldEntryAttemptCurrent(attempt))
            return;

        WorldClientLoadState = WorldClientLoadState.Failed;
        if (attempt != 0)
            AppFlow.CancelWorldEntryAttempt(attempt);
        else
            AppFlow.CancelActiveWorldEntry();

        GameManager manager = Manager;
        if (manager != null && manager.GameState == GameState.IN_GAME)
            manager.GameState = GameState.CHAR_SELECT;

        GameManager.DisconnectZoneSession();

        UnloadGameSceneIfLoadedForFailedEntry();

        Scene menu = SceneManager.GetSceneByName(_menuScene);
        if (menu.IsValid() && menu.isLoaded)
        {
            SetSceneRootsActive(_lobbyScene, true);
            SetSceneRootsActive(_menuScene, true);
            WorldTransitionOverlay.Hide();
            LoginPacketServices.CharSelect?.NotifyEnterWorldFailed(message);
            return;
        }

        WorldTransitionOverlay.Hide();
        LoginPacketServices.CharSelect?.NotifyEnterWorldFailed(message);
        ForceReloadFrontEndSingle();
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
        WorldClientLoadState = WorldClientLoadState.NotStarted;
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