using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

public partial class CharCreationWindow : L2Window
{
    public void SetPlayerTemplates(List<PlayerTemplates> playerTemplates)
    {
        if(_playerTemplates != null)
        {
            if (_playerTemplates.Count > 0) _playerTemplates.Clear();
        }
        
        _playerTemplates = playerTemplates;
    }

    protected override IEnumerator BuildWindow(VisualElement root) {
        InitWindow(root);

        yield return new WaitForEndOfFrame();

        userInputField = (TextField) GetElementById("UserInputField");
        userInputField.AddManipulator(new BlinkingCursorManipulator(userInputField));

        Button createButton = (Button) GetElementById("CreateButton");
        createButton.AddManipulator(new ButtonClickSoundManipulator(createButton));
        createButton.RegisterCallback<ClickEvent>(evt => CreateButtonPressed());

        Button previousButton = (Button)GetElementById("PreviousButton");
        previousButton.AddManipulator(new ButtonClickSoundManipulator(previousButton));
        previousButton.RegisterCallback<ClickEvent>(evt => PreviousButtonPressed());

        VisualElement charDetailWindow = GetElementById("CharCreationDetailWindow");

        pawnRotateWindow = GetElementById("CharacterRotateWindow");
        HideRotatePawnWindow();
        labelError = (Label)GetElementById("LabelError");

        Button pawnRotateLeftButton = pawnRotateWindow.Q<Button>("TurnLeftButton");
        Button pawnRotateRightButton = pawnRotateWindow.Q<Button>("TurnRightButton");
        pawnZoominButton = pawnRotateWindow.Q<Button>("ZoomButton");

        pawnRotateLeftButton.AddManipulator(new ButtonClickSoundManipulator(pawnRotateLeftButton));
        pawnRotateRightButton.AddManipulator(new ButtonClickSoundManipulator(pawnRotateRightButton));
        pawnZoominButton.AddManipulator(new ButtonClickSoundManipulator(pawnZoominButton));

        pawnRotateLeftButton.RegisterCallback<PointerDownEvent>((evt) => {
            pawnRotateLeftButton.CapturePointer(evt.pointerId);
            Creator.BeginRotatePawn(+1);
        }, TrickleDown.TrickleDown);

        pawnRotateRightButton.RegisterCallback<PointerDownEvent>((evt) => {
            pawnRotateRightButton.CapturePointer(evt.pointerId);
            Creator.BeginRotatePawn(-1);
        }, TrickleDown.TrickleDown);

        pawnRotateLeftButton.RegisterCallback<PointerUpEvent>((evt) => {
            Creator.StopRotatingPawn();
            if (pawnRotateLeftButton.HasPointerCapture(evt.pointerId))
                pawnRotateLeftButton.ReleasePointer(evt.pointerId);
        });

        pawnRotateRightButton.RegisterCallback<PointerUpEvent>((evt) => {
            Creator.StopRotatingPawn();
            if (pawnRotateRightButton.HasPointerCapture(evt.pointerId))
                pawnRotateRightButton.ReleasePointer(evt.pointerId);
        });

        // Release outside the button / pointer cancelled: stop turning (capture keeps PointerUp on the button).
        pawnRotateLeftButton.RegisterCallback<PointerCaptureOutEvent>((evt) => Creator.StopRotatingPawn());
        pawnRotateRightButton.RegisterCallback<PointerCaptureOutEvent>((evt) => Creator.StopRotatingPawn());

        pawnZoominButton.RegisterCallback<ClickEvent>((evt) => {
            ToggleZoomin();
        });

        labelError.text = string.Empty;
        VisualElement raceInput = _arrowInputTemplate.Instantiate()[0];
        VisualElement classInput = _arrowInputTemplate.Instantiate()[0];
        VisualElement genderInput = _arrowInputTemplate.Instantiate()[0];
        VisualElement hairstyleInput = _arrowInputTemplate.Instantiate()[0];
        VisualElement hairColorInput = _arrowInputTemplate.Instantiate()[0];
        VisualElement faceInput = _arrowInputTemplate.Instantiate()[0];


        // Appearance arrows empty until sex chosen (#933).
        hairstyleManipulator = new ArrowInputManipulator(hairstyleInput, "Hairstyle", System.Array.Empty<string>(), -1, (index, value) => {
            if (Creator.PawnIndex == -1) {
                hairstyleManipulator.ClearInput();
                return;
            }
            SwitchDetailHeadCamera();
            CharacterRaceAnimation race = Creator.GetRaceAnimator(Creator.PawnIndex);
            RefreshHair(race, hairColorManipulator.Value, hairstyleManipulator.Value);
        });
        hairstyleInput.AddManipulator(hairstyleManipulator);

        hairColorManipulator = new ArrowInputManipulator(hairColorInput, "Hair Color", System.Array.Empty<string>(), -1, (index, value) => {
            if (Creator.PawnIndex == -1) {
                hairColorManipulator.ClearInput();
                return;
            }
            SwitchDetailHeadCamera();
            CharacterRaceAnimation race = Creator.GetRaceAnimator(Creator.PawnIndex);
            RefreshHair(race, hairColorManipulator.Value, hairstyleManipulator.Value);
        });
        hairColorInput.AddManipulator(hairColorManipulator);

        faceManipulator = new ArrowInputManipulator(faceInput, "Face", System.Array.Empty<string>(), -1, (index, value) => {
            if(Creator.PawnIndex == -1) {
                faceManipulator.ClearInput();
                return;
            }
            SwitchDetailHeadCamera();
            CharacterRaceAnimation race = Creator.GetRaceAnimator(Creator.PawnIndex);
            RefreshFace(race, faceManipulator.Value);
        });
        faceInput.AddManipulator(faceManipulator);

        // Empty until class chosen — Interlude sex stage (#933).
        genderManipulator = new ArrowInputManipulator(genderInput, "Gender", System.Array.Empty<string>(), -1, (index, value) => {
            if (classManipulator.Value == "") {
                genderManipulator.ClearInput();
                return;
            }

            int sex = value == "Female" ? LobbyCharacterCreate.SexFemale : LobbyCharacterCreate.SexMale;
            hairstyleManipulator.UpdateValues(LobbyCharacterCreate.HairLabels(sex));
            hairstyleManipulator.ResetInput();
            hairColorManipulator.UpdateValues(new string[] { "Type A", "Type B", "Type C", "Type D" });
            hairColorManipulator.ResetInput();
            faceManipulator.UpdateValues(new string[] { "Type A", "Type B", "Type C" });
            faceManipulator.ResetInput();

            ShowRotatePawnWindow();
            LobbyCharCreatePresentation.Apply(
                LobbyCharCreateStageCatalog.Stage.Sex,
                Creator,
                LoginCamera,
                raceManipulator.Value,
                classManipulator.Value,
                value);
            
        });
        genderInput.AddManipulator(genderManipulator);

        // Empty until race chosen — Interlude step 0 (#933). Race callback fills via ClassNames.
        classManipulator = new ArrowInputManipulator(classInput, "Class", System.Array.Empty<string>(), -1, (index, value) => {
            if(raceManipulator.Value == "Dwarf" && value == "Mystic") {
                classManipulator.ResetInput();
                // Stay on race gallery (Fighter M/F only) — Dwarf has no Mystic (#933).
                LobbyCharCreatePresentation.Apply(
                    LobbyCharCreateStageCatalog.Stage.Race,
                    Creator,
                    LoginCamera,
                    "Dwarf",
                    null,
                    null);
                return;
            }

            if (raceManipulator.Value == "") {
                classManipulator.ClearInput();
                return;
            }

            genderManipulator.UpdateValues(new string[] { "Male", "Female" });
            genderManipulator.ClearInput();
            hairstyleManipulator.UpdateValues(System.Array.Empty<string>());
            hairstyleManipulator.ClearInput();
            hairColorManipulator.UpdateValues(System.Array.Empty<string>());
            hairColorManipulator.ClearInput();
            faceManipulator.UpdateValues(System.Array.Empty<string>());
            faceManipulator.ClearInput();

            HideRotatePawnWindow();
            LobbyCharCreatePresentation.Apply(
                LobbyCharCreateStageCatalog.Stage.Class,
                Creator,
                LoginCamera,
                raceManipulator.Value,
                value,
                null);
        });
        classInput.AddManipulator(classManipulator);

        raceManipulator = new ArrowInputManipulator(raceInput, "Race", LobbyRaceCatalog.RaceNames, -1, (index, value) => {
            classManipulator.UpdateValues(LobbyRaceCatalog.ClassNames(value));
            genderManipulator.ClearInput();
            hairstyleManipulator.UpdateValues(System.Array.Empty<string>());
            hairstyleManipulator.ClearInput();
            hairColorManipulator.UpdateValues(System.Array.Empty<string>());
            hairColorManipulator.ClearInput();
            faceManipulator.UpdateValues(System.Array.Empty<string>());
            faceManipulator.ClearInput();

            HideRotatePawnWindow();
            LobbyCharCreatePresentation.Apply(
                LobbyCharCreateStageCatalog.Stage.Race,
                Creator,
                LoginCamera,
                value,
                null,
                null);
            SetlabelError("");
            LoginForestMusic.PlayCharCreateRace(value);
        });
        raceInput.AddManipulator(raceManipulator);

        raceManipulator.ClearInput();

        charDetailWindow.Add(raceInput);
        charDetailWindow.Add(classInput);
        charDetailWindow.Add(genderInput);
        charDetailWindow.Add(hairstyleInput);
        charDetailWindow.Add(hairColorInput);
        charDetailWindow.Add(faceInput);
    }
}
