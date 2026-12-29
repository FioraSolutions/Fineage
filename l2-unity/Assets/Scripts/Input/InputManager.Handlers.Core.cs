using System;
using UnityEngine;
using UnityEngine.Animations;
using System.Collections.Generic;
using UnityEngine.InputSystem;

public partial class InputManager : MonoBehaviour
{
    void Update()
    {
        UpdateInputs();
    }

    void OnDisable()
    {
        ClearRightClickPointerCapture();
    }

    void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus)
            ClearRightClickPointerCapture();
    }

    void ClearRightClickPointerCapture()
    {
        _rightClickStartedOverUi = false;
        _rightClickOrbitDrag = false;
        TurnCamera = false;
        _prevRightMouseHeldForSynthetic = Mouse.current != null && Mouse.current.rightButton.isPressed;
        SystemUIPacketServices.Ui?.EnableMouse();
    }
}
