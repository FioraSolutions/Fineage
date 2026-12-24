using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;
using Object = UnityEngine.Object;

public partial class CharacterSelector
{
    public void SetLobbyCharacters(IReadOnlyList<LobbyCharacter> characters, int preselectId)
    {
        _lobbyMode = true;
        _lobbyCharacters = characters == null
            ? new List<LobbyCharacter>()
            : new List<LobbyCharacter>(characters);
        _selectedCharacterSlot = -1;
        _selectedLobbyIndex = -1;

        if (_lobbyRosterBuildCoroutine != null)
        {
            StopCoroutine(_lobbyRosterBuildCoroutine);
            _lobbyRosterBuildCoroutine = null;
        }

        int buildGeneration = _lobbyRosterBuild.BeginNext();
        int rosterCount = Mathf.Min(_lobbyCharacters.Count, LobbyRosterVisualRebuildPlanner.MaxLobbyPawnSlots);
        PrepareLobbyRosterSlotList(rosterCount);
        _lobbyRosterBuildCoroutine = StartCoroutine(RunLobbyRosterBuildCoroutine(buildGeneration, preselectId));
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
        ResetLobbyRefs();
        _lobbySlotFingerprints.Clear();
        _charSelectCamera = null;
    }

    void ResetLobbyRefs()
    {
        _container = null;
        _characterGameObjects = new List<GameObject>();
        _selectedCharacterSlot = -1;
        _selectedLobbyIndex = -1;
        _lobbyCharacters = null;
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
