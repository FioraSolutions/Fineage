using System;
using UnityEngine;

/// <summary>
/// Single lobby path for the char-create rotate / zoom buttons (CharacterRotateWindow:
/// TurnLeftButton, ZoomButton, TurnRightButton) and, later, the same controls on char select.
/// Hold-to-rotate turns the pawn yaw while the button is held; the pawn keeps the new yaw after release
/// because the lobby arrival facing (<see cref="SelectableCharacterEntity"/>) adopts it as its slot yaw.
/// Zoom toggles the gender body camera and its detail (face) child camera.
/// Hold rate 69 deg/s is carried from the pre-#2347 CharacterCreator.Update (no Interlude constant available:
/// Engine.dll lobby code is Themida-packed).
/// </summary>
public sealed class LobbyPawnViewManipulator
{
    public const float LobbyPawnYawDegreesPerSecond = 69f;

    readonly LoginCameraManager _loginCamera;
    Transform _rotationTarget;
    bool _holdRotate;
    int _holdDirection;

    public LobbyPawnViewManipulator(LoginCameraManager loginCamera)
    {
        if (loginCamera == null)
            throw new ArgumentNullException(nameof(loginCamera));
        _loginCamera = loginCamera;
    }

    public Transform RotationTarget => _rotationTarget;

    public void SetRotationTarget(Transform target)
    {
        if (_rotationTarget != target)
            _holdRotate = false;
        _rotationTarget = target;
    }

    /// <summary>TurnLeftButton held (same yaw sign as the pre-#2347 binding: left = +yaw).</summary>
    public void BeginRotateLeft()
    {
        BeginRotate(+1);
    }

    public void BeginRotateRight()
    {
        BeginRotate(-1);
    }

    void BeginRotate(int direction)
    {
        if (_rotationTarget == null)
        {
            throw new InvalidOperationException(
                "[LobbyPawnViewManipulator] rotate pressed but no lobby pawn is selected (char-create sex stage did not select a pawn).");
        }

        _holdRotate = true;
        _holdDirection = direction;
    }

    public void EndRotate()
    {
        _holdRotate = false;
    }

    /// <summary>Same step CharacterCreator.Update applies every frame while a rotate button is held.</summary>
    public void AdvanceHoldRotation(float elapsedSeconds)
    {
        if (!_holdRotate || _rotationTarget == null)
            return;
        if (elapsedSeconds < 0f)
            throw new ArgumentOutOfRangeException(nameof(elapsedSeconds));

        float yaw = _rotationTarget.eulerAngles.y + _holdDirection * LobbyPawnYawDegreesPerSecond * elapsedSeconds;
        _rotationTarget.eulerAngles = new Vector3(0f, yaw, 0f);

        SelectableCharacterEntity selectable = _rotationTarget.GetComponent<SelectableCharacterEntity>();
        if (selectable != null)
            selectable.KeepCurrentYawAsSlotFacing();
    }

    public bool IsDetailZoomed => _loginCamera.IsDetailZoomActive;

    /// <summary>ZoomButton: body view -> face view, face view -> body view. Returns the new zoomed state.</summary>
    public bool ToggleDetailZoom()
    {
        if (_loginCamera.IsDetailZoomActive)
            _loginCamera.ZoomOut();
        else
            _loginCamera.ZoomIn();
        return _loginCamera.IsDetailZoomActive;
    }
}
