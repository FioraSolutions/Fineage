using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class LobbyFlowController
{
    Coroutine _pendingWorldEntry;
    Coroutine _pendingCharCreation;
    bool _worldEntryRequested;

    public void CancelPendingStartupTransitions()
    {
        _worldEntryRequested = false;
        MonoBehaviour host = _game as MonoBehaviour;
        if (host == null)
            return;

        if (_pendingWorldEntry != null)
        {
            host.StopCoroutine(_pendingWorldEntry);
            _pendingWorldEntry = null;
        }

        if (_pendingCharCreation != null)
        {
            host.StopCoroutine(_pendingCharCreation);
            _pendingCharCreation = null;
        }
    }

    public void OnCharacterSelect()
    {
        MonoBehaviour host = _game as MonoBehaviour;
        if (host == null)
            return;

        CancelPendingStartupTransitions();
        _worldEntryRequested = true;
        _game.IsSwitchingServer = true;
        _game.WorldSpawnReady = false;
        _pendingWorldEntry = host.StartCoroutine(EnterWorldWhenStartupReady());
    }

    IEnumerator EnterWorldWhenStartupReady()
    {
        if (!LoginPresentationGate.IsWorldPhaseSettled)
            yield return LoginStartupRunner.WaitUntilWorldReady();

        if (!IsWorldEntryStillValid())
        {
            _game.IsSwitchingServer = false;
            _pendingWorldEntry = null;
            yield break;
        }

        if (LoginPresentationGate.HasStartupFailed)
        {
            Debug.LogError(
                "[LobbyFlow] world entry blocked — startup failed: "
                + LoginPresentationGate.StartupFailureReason);
            _game.IsSwitchingServer = false;
            _pendingWorldEntry = null;
            yield break;
        }

        if (TryScenes(out ISceneLoader scenes))
            yield return scenes.WaitUntilGameHudPreloadComplete();

        if (!IsWorldEntryStillValid())
        {
            _game.IsSwitchingServer = false;
            _pendingWorldEntry = null;
            yield break;
        }

        _game.GameState = GameState.IN_GAME;

        LoginUi.StartLoading();
        if (TryScenes(out ISceneLoader loader))
            loader.LoadSWMap();

        _worldEntryRequested = false;
        _pendingWorldEntry = null;
    }

    public void OnCreateUser(List<PlayerTemplates> playerTemplates)
    {
        MonoBehaviour host = _game as MonoBehaviour;
        if (host == null)
            return;

        CancelPendingStartupTransitions();
        _pendingCharCreation = host.StartCoroutine(ShowCharCreationWhenStartupReady(playerTemplates));
    }

    IEnumerator ShowCharCreationWhenStartupReady(List<PlayerTemplates> playerTemplates)
    {
        if (!LoginPresentationGate.IsWorldPhaseSettled)
            yield return LoginStartupRunner.WaitUntilWorldReady();

        if (!IsCharCreationStillValid())
        {
            _pendingCharCreation = null;
            yield break;
        }

        if (LoginPresentationGate.HasStartupFailed)
        {
            Debug.LogError(
                "[LobbyFlow] char creation blocked — startup failed: "
                + LoginPresentationGate.StartupFailureReason);
            _pendingCharCreation = null;
            yield break;
        }

        _game.GameState = GameState.CHAR_CREATION;

        LoginCamera.SwitchCamera("Login");

        LoginUi.SetCharTemplations(playerTemplates);
        LoginUi.ShowCharCreationWindow();

        _pendingCharCreation = null;
    }

    bool IsWorldEntryStillValid()
    {
        if (!_worldEntryRequested)
            return false;

        if (_game.GameState == GameState.IN_GAME)
            return false;

        NetSession session = NetSession.TryGetBound();
        if (!_game.IsSwitchingServer && session != null && !session.IsLobbyConnected)
            return false;

        return _game.GameState == GameState.CHAR_SELECT
            || _game.GameState == GameState.CHAR_CREATION;
    }

    bool IsCharCreationStillValid()
    {
        return _game.GameState == GameState.CHAR_SELECT || _game.GameState == GameState.CHAR_CREATION;
    }
}