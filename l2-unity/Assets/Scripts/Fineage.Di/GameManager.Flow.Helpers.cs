using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

public partial class GameManager : MonoBehaviour, IGameManager
{
    public void RestartToCharacterSelect()
    {
        StartCoroutine(RestartToZoneLobbyRoutine());
    }

    public void QuitGame()
    {
        Debug.Log("[Fineage] exit game");
        DisconnectZoneSession();
        PlayModeExit.Stop();
    }

    IEnumerator RestartToZoneLobbyRoutine()
    {
        Debug.Log("[Fineage] restart → character select (zone lobby)");
        if (_zoneTransport == null)
        {
            Debug.LogError("[GameManager] IZoneTransport missing — cannot return to character select after restart.");
            yield break;
        }

        _zoneTransport.BeginZoneLobbyRestartToCharacterSelect();
        IsSwitchingServer = false;
        WorldSpawnReady = false;
        GameState = GameState.CHAR_SELECT;
        AppFlow.SyncCharSelectPhase();
        MusicPlayback.TryClear();
        LoadMenuScene();
        yield break;
    }
}
