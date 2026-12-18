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

    // Zoom state lives on the lobby camera (body <-> face), so the icon follows the real view even
    // after hair/face arrows moved the camera to the head view (#2347).
    private void ToggleZoomin() {
        bool zoomed = Creator.PawnView.ToggleDetailZoom();
        if (zoomed)
            pawnZoominButton.AddToClassList("toggle");
        else
            pawnZoominButton.RemoveFromClassList("toggle");
    }

}
