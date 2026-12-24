using System.Collections.Generic;
using UnityEngine;
using VContainer;

public sealed partial class LobbyFlowController
{
    public void OnReceivedServerList(byte lastServer, List<ServerData> serverData, Dictionary<int, int> charsOnServers)
    {
        _game.GameState = GameState.SERVER_LIST;

        LoginUi.ShowServerSelectWindow();

        ServerSelect.UpdateServerList(lastServer, serverData, charsOnServers);
    }

    public void OnAuthAllowed()
    {
        if (!LoginPresentationGate.IsAccountLobbyReady)
        {
            Debug.LogError(
                "[LobbyFlow] OnAuthAllowed before lobby tables finished — char gear may be incomplete");
        }

        _game.GameState = GameState.CHAR_SELECT;
        AppFlow.EnsureFrontEndRevealedForAuth();
        AppFlow.SyncCharSelectPhase();
        LoginUi.ShowCharSelectWindow();

        CharacterSelector selector = LoginPacketServices.Characters;
        if (selector == null || !selector.IsLobbyRosterPresentationPending())
            LobbyCharSelectHallPresentation.TrySwitchToCharSelectHall();
        else
            LobbyCharSelectHallPresentation.ScheduleCharSelectHallWatchdogIfNeeded();
    }

    public void OnCreateUserFail(string text)
    {
        LoginUi.ShowCharCreationError(text);
    }
}