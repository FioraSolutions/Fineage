using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;
using System.Linq;
using System.Collections.Generic;
using VContainer;

public partial class CharSelectWindow : L2Window
{
    protected override IEnumerator BuildWindow(VisualElement root) {
        InitWindow(root);

        yield return new WaitForEndOfFrame();

        _startButton = (Button) GetElementById("btnStart");
        _startButton.AddManipulator(new ButtonClickSoundManipulator(_startButton));
        _startButton.RegisterCallback<ClickEvent>(evt => StartGamePressed());

        _deleteButton = (Button)GetElementById("btnDelete");
        _deleteButton.AddManipulator(new ButtonClickSoundManipulator(_deleteButton));
        _deleteButton.RegisterCallback<ClickEvent>(evt => DeletePressed());
        _deleteButtonLabel = _deleteButton.Q<Label>("ButtonLabel");

        _createButton = (Button)GetElementById("btnCreate");
        _createButton.AddManipulator(new ButtonClickSoundManipulator(_createButton));
        _createButton.RegisterCallback<ClickEvent>(evt => CreatePressed());

        Button reloginButton = (Button)GetElementById("btnReLogin");
        reloginButton.AddManipulator(new ButtonClickSoundManipulator(reloginButton));
        reloginButton.RegisterCallback<ClickEvent>(evt => ReLoginPressed());

        VisualElement userNameInputContainer = GetElementById("UserSelectContainer");
        _charNameManipulator = new LobbyCharacterCombo(userNameInputContainer, (index, value) => {
            if (_lobbyCharacters != null)
                Characters.SelectLobbyCharacter(index);
            else
                Characters.SelectInterludeCharacter(index);
        });

        _levelClassLabel = (Label)GetElementById("LevelClassLabel");
        _hpLabel = (Label)GetElementById("HPText");
        _mpLabel = (Label)GetElementById("MPText");
        _expLabel = (Label)GetElementById("ExpText");
        _spLabel = (Label)GetElementById("SPLabel");
        _karmaLabel = (Label)GetElementById("KarmaLabel");

        _HPBar = GetElementById("LobbyHPBar");
        _HPBarBG = GetElementById("HPBarBG");
        _MPBarBG = GetElementById("MPBarBG");
        _MPBar = GetElementById("LobbyMPBar");
        _ExpBar = GetElementById("ExpBar");
        _ExpBarBG = GetElementById("ExpBarBG");


        // Status line lives in the bottom strip authored in CharSelectWindow.uxml.
        _lobbyStatus = (Label)GetElementById("LobbyStatusLabel");
        if (_lobbyStatus == null)
            Debug.LogError("[CharSelect] CharSelectWindow.uxml is missing LobbyStatusLabel in CharSelectStatusStrip.");

        ApplyLobbyScreenAnchors();

        // Three full-height flex columns; only named chrome must pick so world pawn clicks work.
        ConfigureWorldClickThrough();

        SetEmptyData();
        if (_lobbyCharacters != null)
        {
            int selected = _lobbySelectIndex;
            ApplyLobbyNames();
            if (selected >= 0)
                SelectLobbySlot(selected);
        }
    }

    void ApplyLobbyScreenAnchors()
    {
        // The status panel is laid out natively in UXML/USS (.cs-panel: top-left 24,27 like NCLobbyWnd_CharInfo).
        // Neither Apply nor PlaceOnly is used here: Apply would instantiate the extracted HPBar/MPBar/EXPBar
        // controls on top of the panel, and PlaceOnly would force the old 256x108 raster size.
        // Start and menu panels are laid out natively in UXML/USS too (.char-select-start / .char-select-menu).
        // InterludeWindowLayout.Apply is not used: it instantiates the extracted btnStart/btnCreate/btnDelete/
        // btnReLogin controls on top of the UXML buttons, which drew every caption twice.
    }

    void ConfigureWorldClickThrough()
    {
        if (_windowEle == null)
            return;

        _windowEle.pickingMode = PickingMode.Ignore;
        foreach (VisualElement column in _windowEle.Children())
            column.pickingMode = PickingMode.Ignore;

        string[] chromeIds =
        {
            "CharSelectDetailWindow",
            "StartButtonWindow",
            "MenuWindow",
            "UserSelectContainer",
        };
        for (int i = 0; i < chromeIds.Length; i++)
        {
            VisualElement chrome = GetElementById(chromeIds[i]);
            if (chrome != null)
                chrome.pickingMode = PickingMode.Position;
        }
    }
}
