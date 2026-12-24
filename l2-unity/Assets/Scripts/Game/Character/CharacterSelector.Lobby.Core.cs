using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;
using Object = UnityEngine.Object;

public partial class CharacterSelector
{
    public void SetLobbyCharacters(IReadOnlyList<LobbyCharacter> characters, int preselectId)
    {
        LobbyRosterLoginWarmup.YieldToRosterBuild();
        _lobbyMode = true;
        _lobbyCharacters = characters == null
            ? new List<LobbyCharacter>()
            : new List<LobbyCharacter>(characters);
        _selectedCharacterSlot = -1;
        _selectedLobbyIndex = -1;

        _pendingLobbyRosterBuild = false;
        if (_lobbyRosterBuildCoroutine != null)
        {
            StopCoroutine(_lobbyRosterBuildCoroutine);
            _lobbyRosterBuildCoroutine = null;
        }

        int buildGeneration = _lobbyRosterBuild.BeginNext();
        int rosterCount = Mathf.Min(_lobbyCharacters.Count, LobbyRosterVisualRebuildPlanner.MaxLobbyPawnSlots);
        _pawnData = LogonGrps;
        PrepareLobbyRosterSlotList(rosterCount);
        ResetRetainedLobbyPawnPositions();
        StartLobbyRosterBuildCoroutine(buildGeneration, preselectId);
    }

    void StartLobbyRosterBuildCoroutine(int buildGeneration, int preselectId)
    {
        _pendingLobbyRosterBuild = false;
        if (_lobbyRosterBuildCoroutine != null)
        {
            LobbyRosterWorkHost.StopCoroutine(this, _lobbyRosterBuildCoroutine);
            _lobbyRosterBuildCoroutine = null;
        }

        IEnumerator routine = RunLobbyRosterBuildCoroutine(buildGeneration, preselectId);
        if (LobbyRosterWorkHost.TryStartCoroutine(this, routine, out Coroutine started))
        {
            _lobbyRosterBuildCoroutine = started;
            return;
        }

        _pendingLobbyRosterBuild = true;
        _pendingLobbyRosterBuildGeneration = buildGeneration;
        _pendingLobbyRosterPreselectId = preselectId;
    }

    public void ClearLobbyVisuals()
    {
        CancelLobbyRosterBuild();
        if (_characterGameObjects != null)
        {
            for (int i = 0; i < _characterGameObjects.Count; i++)
            {
                if (_characterGameObjects[i] != null)
                    UnityEngine.Object.Destroy(_characterGameObjects[i]);
            }
        }

        if (_container != null)
        {
            UnityEngine.Object.Destroy(_container);
            _container = null;
        }

        // Roster refresh stays in lobby: keep _charSelectCamera (SwitchCamera("CharSelect") already ran and
        // won't run again, so nulling it here made Update() bail and clicks did nothing).
        ResetLobbyRefs();
        _lobbySlotFingerprints.Clear();
    }

    public void ForgetLobbyVisuals()
    {
        CancelLobbyRosterBuild();
        _pendingLobbyRosterBuild = false;
        ResetLobbyRefs();
        _lobbySlotFingerprints.Clear();
        _lobbyCharacters = null;
        _charSelectCamera = null;
    }

    void ResetLobbyRefs()
    {
        _container = null;
        _characterGameObjects = new List<GameObject>();
        _selectedCharacterSlot = -1;
        _selectedLobbyIndex = -1;
    }

    void ResetRetainedLobbyPawnPositions()
    {
        if (_pawnData == null || _pawnData.Count < 8 || _characterGameObjects == null)
            return;
        int count = Mathf.Min(_characterGameObjects.Count, LobbyRosterVisualRebuildPlanner.MaxLobbyPawnSlots);
        for (int i = 0; i < count; i++)
        {
            if (_characterGameObjects[i] != null)
                MoveLobbyPawn(i, i);
        }
    }

    void EnsureCharacterContainer()
    {
        if (_container == null)
        {
            _container = new GameObject("Characters");
            LobbyPresentation.Host(_container);
        }

        if (_characterGameObjects == null)
            _characterGameObjects = new List<GameObject>();
    }
}
