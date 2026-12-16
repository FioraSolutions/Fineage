using System;
using UnityEngine;
using VContainer;

/// <summary>
/// Single lobby path for pawn yaw (char create + char select) and detail zoom toggles on <see cref="LoginCameraManager"/>.
/// Hold-to-rotate uses the same deg/s as legacy char-create (69f) tuned for Interlude lobby preview.
/// </summary>
public sealed class LobbyPawnViewManipulator : MonoBehaviour
{
    public const float LobbyPawnYawDegreesPerSecond = 69f;

    [Inject] LoginCameraManager _loginCamera;

    Transform _rotationTarget;
    bool _holdRotate;
    bool _holdRotateRight;

    public void SetRotationTarget(Transform target)
    {
        _rotationTarget = target;
        if (target == null)
            _holdRotate = false;
    }

    public void BeginRotateRight(bool rotateRight)
    {
        if (_rotationTarget == null)
        {
            throw new InvalidOperationException(
                "[LobbyPawnViewManipulator] BeginRotateRight: no lobby pawn target — SelectPawn/SelectCharacter did not register a transform.");
        }

        _holdRotate = true;
        _holdRotateRight = rotateRight;
    }

    public void EndRotate()
    {
        _holdRotate = false;
    }

    public bool IsDetailZoomed => _loginCamera != null && _loginCamera.IsDetailZoomActive;

    public void ToggleDetailZoom()
    {
        if (_loginCamera == null)
        {
            throw new InvalidOperationException(
                "[LobbyPawnViewManipulator] ToggleDetailZoom: LoginCameraManager missing from lobby scope.");
        }

        if (_loginCamera.IsDetailZoomActive)
            _loginCamera.ZoomOut();
        else
            _loginCamera.ZoomIn();
    }

    void Update()
    {
        if (!_holdRotate || _rotationTarget == null)
            return;

        float delta = LobbyPawnYawDegreesPerSecond * Time.deltaTime;
        Vector3 euler = _rotationTarget.eulerAngles;
        float y = euler.y + (_holdRotateRight ? delta : -delta);
        _rotationTarget.eulerAngles = new Vector3(0f, y, 0f);
    }
}