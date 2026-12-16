using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

public partial class CharCreationWindow
{
    private void PreviousButtonPressed() {
        classManipulator.ClearInput();
        genderManipulator.ClearInput();
        hairstyleManipulator.ClearInput();
        hairColorManipulator.ClearInput();
        faceManipulator.ClearInput();
        raceManipulator.ClearInput();
        userInputField.value = "";
        SetlabelError("");
        ReleaseCreatePawns();
        Manager.OnAuthAllowed();
    }

    public void ReleaseCreatePawns()
    {
        if (Creator != null)
            Creator.DestroyAllPawns();
        isInit = false;
    }

    private void ShowRotatePawnWindow() {
        pawnRotateWindow.style.display = DisplayStyle.Flex;

        if (pawnZoominButton.ClassListContains("toggle")) {
            pawnZoominButton.RemoveFromClassList("toggle");
        }
    }

    private void HideRotatePawnWindow() {
        pawnRotateWindow.style.display = DisplayStyle.None;
    }

    private void ToggleZoomin(bool removeOnly) {
        LobbyPawnViewManipulator pawnView = LoginPacketServices.PawnView;
        if (pawnView == null)
        {
            throw new InvalidOperationException(
                "[CharCreationWindow] ToggleZoomin: LobbyPawnViewManipulator missing from login scope.");
        }

        pawnView.ToggleDetailZoom();

        if (pawnView.IsDetailZoomed)
            pawnZoominButton.AddToClassList("toggle");
        else
            pawnZoominButton.RemoveFromClassList("toggle");
    }

}
