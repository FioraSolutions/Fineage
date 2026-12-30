using System;
using UnityEngine;
using UnityEngine.InputSystem;

public partial class InputManager : MonoBehaviour
{
    /// <summary>
    /// EditMode #3019 tests queue mouse events without a paired PlayerInput user; direct poll is required.
    /// </summary>
    internal static bool UseDirectMousePolling;

    Func<InGamePointerInputFrame> _samplePointerInputFrame;

    void ConfigurePointerInputSampling()
    {
        _samplePointerInputFrame = UseDirectMousePolling
            ? SamplePointerFromDirectMouse
            : SamplePointerFromInputActions;
    }

    InGamePointerInputFrame SamplePointerFromInputActions() =>
        InGamePointerInputFrame.SampleFromInputActions(
            _leftClickAction,
            _rightClickAction,
            _cameraAxisAction,
            _zoomAxisAction);

    InGamePointerInputFrame SamplePointerFromDirectMouse() =>
        InGamePointerInputFrame.SampleFromDirectMouse(ref _prevRightMouseHeldForSynthetic);
}