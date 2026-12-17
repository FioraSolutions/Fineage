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

        LobbyPawnRotateZoomButtonBindings.SyncZoomToggleClass(pawnZoominButton, detailZoomed: false);
    }

    private void HideRotatePawnWindow() {
        pawnRotateWindow.style.display = DisplayStyle.None;
    }

    private void ToggleZoomin(bool removeOnly) {
        LobbyPawnViewManipulator pawnView = LoginPacketServices.PawnView;
        if (!removeOnly)
            pawnView.ToggleDetailZoom();

        LobbyPawnRotateZoomButtonBindings.SyncZoomToggleClass(pawnZoominButton, pawnView.IsDetailZoomed);
    }

}
