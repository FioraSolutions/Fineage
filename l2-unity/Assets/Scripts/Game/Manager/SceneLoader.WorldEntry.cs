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

        _swMapLoadCoroutine = StartCoroutine(LoadSWMapRoutineTracked(playerInfo.Identity.GetL2jPos()));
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

            yield return UnloadLobbyScenesAfterGameActive(attempt);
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

            _ = session.SelectCharacter(
                _pendingEntryCharacter.Id,
                _pendingEntryCharacter.Name,
                _pendingEntryCharacter.Slot);
        }
        finally
        {
            _worldEntryFromCharSelectCoroutine = null;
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
        WorldClientLoadState = WorldClientLoadState.Failed;
        AppFlow.CancelWorldEntryAttempt(attempt);
        WorldTransitionOverlay.Hide();
        LoginPacketServices.CharSelect?.NotifyEnterWorldFailed(message);
        ForceReloadFrontEndSingle();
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

        SceneManager.LoadScene(_menuScene, LoadSceneMode.Single);
        StartCoroutine(LoadLobbyAndCacheGame());
    }
}