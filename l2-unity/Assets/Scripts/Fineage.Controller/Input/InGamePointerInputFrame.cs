using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// One frame of mouse / camera-axis input for in-game pointer handling.
/// EditMode tests sample from <see cref="PollInput"/>; play mode uses bound <see cref="InputAction"/>s.
/// </summary>
public readonly struct InGamePointerInputFrame
{
    public Vector2 CameraAxis { get; init; }
    public bool CameraMoving { get; init; }
    public bool LeftClickDown { get; init; }
    public bool LeftClickHeld { get; init; }
    public bool RightClickDown { get; init; }
    public bool RightClickUp { get; init; }
    public bool RightClickHeld { get; init; }
    public float RawScrollY { get; init; }

    public static InGamePointerInputFrame SampleFromInputActions(
        InputAction leftClick,
        InputAction rightClick,
        InputAction cameraAxis,
        InputAction zoomAxis)
    {
        Vector2 axis = cameraAxis.ReadValue<Vector2>();
        return new InGamePointerInputFrame
        {
            CameraAxis = axis,
            CameraMoving = axis.x != 0f || axis.y != 0f,
            LeftClickDown = leftClick.WasPerformedThisFrame(),
            LeftClickHeld = leftClick.IsPressed(),
            RightClickDown = rightClick.WasPerformedThisFrame(),
            RightClickUp = rightClick.WasReleasedThisFrame(),
            RightClickHeld = rightClick.IsPressed(),
            RawScrollY = zoomAxis.ReadValue<float>(),
        };
    }

    /// <summary>
    /// Direct device poll with synthetic edge detection (EditMode / queued <see cref="InputSystem"/> events).
    /// </summary>
    public static InGamePointerInputFrame SampleFromDirectMouse(ref bool prevRightHeld)
    {
        Vector2 axis = PollInput.MouseDelta;
        bool rightHeld = PollInput.RightMouseHeld;
        bool rightDown = rightHeld && !prevRightHeld;
        bool rightUp = !rightHeld && prevRightHeld;
        prevRightHeld = rightHeld;

        return new InGamePointerInputFrame
        {
            CameraAxis = axis,
            CameraMoving = axis.x != 0f || axis.y != 0f,
            LeftClickDown = PollInput.LeftMouseDown,
            LeftClickHeld = PollInput.LeftMouseHeld,
            RightClickDown = rightDown,
            RightClickUp = rightUp,
            RightClickHeld = rightHeld,
            RawScrollY = PollInput.ScrollDelta.y,
        };
    }
}