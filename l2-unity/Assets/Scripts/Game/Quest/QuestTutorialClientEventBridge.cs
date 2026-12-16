using UnityEngine;

/// <summary>
/// Watches gameplay input for armed Interlude tutorial client events and sends
/// <c>RequestTutorialClientEvent</c> through <see cref="QuestTutorialClientEvents"/>.
/// </summary>
public sealed class QuestTutorialClientEventBridge : MonoBehaviour
{
    const float MoveDetectMeters = 0.25f;
    const float CameraRotateDetectDegrees = 0.5f;

    Vector3 _lastPlayerPosition;
    bool _havePlayerPosition;
    float _lastCameraYaw;
    float _lastCameraPitch;
    bool _haveCameraAngles;
    bool _rightPressHadCameraDrag;

    void Update()
    {
        TickPlayerMoved();
        TickCameraRotated();
        TickPovInitialized();
    }

    void TickPlayerMoved()
    {
        if (!QuestTutorialClientEvents.IsEnabled(InterludeTutorialClientEventCatalog.PlayerMovedId))
            return;

        PlayerController player = ControllerPacketServices.Player;
        if (player == null)
            return;

        Vector3 pos = player.transform.position;
        if (!_havePlayerPosition)
        {
            _lastPlayerPosition = pos;
            _havePlayerPosition = true;
            return;
        }

        Vector3 delta = pos - _lastPlayerPosition;
        delta.y = 0f;
        if (delta.sqrMagnitude < MoveDetectMeters * MoveDetectMeters)
            return;

        _lastPlayerPosition = pos;
        QuestTutorialClientEvents.TryFireByTrigger(InterludeTutorialClientEventTrigger.PlayerMoved);
    }

    void TickCameraRotated()
    {
        if (!QuestTutorialClientEvents.IsEnabled(InterludeTutorialClientEventCatalog.CameraRotatedId))
            return;

        InputManager input = ControllerPacketServices.Input;
        CameraController camera = CameraPacketServices.Controller;
        if (input == null || camera == null || !input.TurnCamera)
            return;

        if (!camera.TryGetOrbitYawPitch(out float yaw, out float pitch))
            return;

        if (!_haveCameraAngles)
        {
            _lastCameraYaw = yaw;
            _lastCameraPitch = pitch;
            _haveCameraAngles = true;
            return;
        }

        float yawDelta = Mathf.Abs(Mathf.DeltaAngle(_lastCameraYaw, yaw));
        float pitchDelta = Mathf.Abs(_lastCameraPitch - pitch);
        _lastCameraYaw = yaw;
        _lastCameraPitch = pitch;

        if (yawDelta < CameraRotateDetectDegrees && pitchDelta < CameraRotateDetectDegrees)
            return;

        QuestTutorialClientEvents.TryFireByTrigger(InterludeTutorialClientEventTrigger.CameraRotated);
    }

    void TickPovInitialized()
    {
        if (!QuestTutorialClientEvents.IsEnabled(InterludeTutorialClientEventCatalog.PovInitializedId))
        {
            _rightPressHadCameraDrag = false;
            return;
        }

        InputManager input = ControllerPacketServices.Input;
        CameraController camera = CameraPacketServices.Controller;
        if (input == null || camera == null)
            return;

        if (input.RightClickDown)
            _rightPressHadCameraDrag = false;

        if (input.TurnCamera && input.CameraMoving)
            _rightPressHadCameraDrag = true;

        if (!input.RightClickUp || _rightPressHadCameraDrag)
            return;

        camera.InitializePovToCharacterFacing();
        QuestTutorialClientEvents.TryFireByTrigger(InterludeTutorialClientEventTrigger.PovInitialized);
    }
}