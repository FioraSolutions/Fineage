using UnityEngine;
using System;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.UIElements;
using VContainer;

public partial class CharSelectWindow
{
    public CharSelectInfoPackage GetSelectChar()
    {
        return _selectChar;
    }

    private void StartGamePressed()
    {
        LobbyCharacter selected = SelectedLobbyCharacter();
        if (!LobbyCharacterText.CanEnter(selected) || !_enterWorld.TryBegin())
            return;
        if (_startButton != null)
            _startButton.SetEnabled(false);
        ShowLobbyStatus(L10n.Get("ui.char_select.entering"));
#pragma warning disable CS0618
        SceneLoader loader = SceneLoader.Instance;
#pragma warning restore CS0618
        if (loader == null)
        {
            NotifyEnterWorldFailed("Could not enter the world. Try again.");
            return;
        }

        var entry = new WorldEntryCharacter(selected.Id, selected.Name, selected.Slot);
        if (!loader.TryStartWorldEntryFromCharSelect(entry))
            NotifyEnterWorldFailed("Could not enter the world. Try again.");
    }
}
