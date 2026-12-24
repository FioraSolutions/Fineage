using System;
using UnityEngine;

public partial class CameraController
{
    bool _orbitDragTutorialArmed;

    private void UpdateInputs()
    {
        InputManager input = ControllerPacketServices.Input;
        if (input == null)
            throw new InvalidOperationException("[Camera] ControllerPacketServices.Input is not bound.");

        if (!input.TurnCamera)
        {
            _orbitDragTutorialArmed = false;
            return;
        }

        Vector2 axis = input.CameraAxis;
        ApplyOrbitDrag(axis);
    }

    /// <summary>Orbit look while RMB is held (tutorial_03). Called from <see cref="UpdateInputs"/>.</summary>
    public void ApplyOrbitDrag(Vector2 axis)
    {
        if (axis.x != 0f || axis.y != 0f)
        {
            if (!_orbitDragTutorialArmed)
            {
                _orbitDragTutorialArmed = true;
                QuestTutorialClientEvents.TryFireByTrigger(InterludeTutorialClientEventTrigger.CameraRotated);
            }

            _x += axis.x * _camSpeed;
            _y -= axis.y * _camSpeed;
            _y = ClampAngle(_y, -80f, 80f);
        }
    }

    private void UpdateZoom()
    {
        InputManager input = ControllerPacketServices.Input;
        if (input == null)
            throw new InvalidOperationException("[Camera] ControllerPacketServices.Input is not bound.");

        float scrollAxis = input.ZoomAxis;
        if (Mathf.Approximately(scrollAxis, 0f))
            return;

        _desiredZoomOffsetUu = InterludeCameraZoom.ClampOffsetUu(
            _desiredZoomOffsetUu - scrollAxis * InterludeCameraZoom.ZoomUuPerScrollUnit);
        // Plain scroll: the view distance takes the new zoom at once, no catch-up crawl.
        _currentZoomOffsetUu = _desiredZoomOffsetUu;
    }

    float IdealOrbitDistanceMeters()
    {
        return InterludeCameraZoom.ViewDistanceMeters(_currentZoomOffsetUu, WorldScale);
    }

    private void UpdatePosition()
    {
        Quaternion rotation = Quaternion.Euler(_y, _x, 0f);
        _lookAt = LookAtPoint();

        if (_smoothCamera)
        {
            if (_lerpLookAt == Vector3.zero)
            {
                _lerpLookAt = _lookAt;
            }

            _lerpLookAt = Vector3.Lerp(_lerpLookAt, _lookAt, _smoothness * Time.deltaTime);
        }
        else
        {
            _lerpLookAt = _lookAt;
        }

        float desiredDistance = IdealOrbitDistanceMeters();
        if (!_disableCollisionZoom)
        {
            if (_collisionDetector == null && _camera != null)
            {
                _collisionDetector = new CameraCollisionDetection(_camera, _target, _camOffset, _collisionMask);
            }

            if (_collisionDetector != null)
            {
                _collisionDetector.DetectSphereCollision(
                    _lerpLookAt,
                    rotation,
                    desiredDistance,
                    L2CollisionRadiusMeters * WorldScale,
                    L2TraceExtraMeters * WorldScale);
                desiredDistance = _collisionDetector.AdjustedDistance;
            }
        }

        _currentDistance = desiredDistance;
        Vector3 adjustedPosition = _lerpLookAt + rotation * (Vector3.forward * -_currentDistance);
        if (float.IsNaN(adjustedPosition.x))
        {
            return;
        }

        transform.SetPositionAndRotation(adjustedPosition, rotation);
    }

    /// <summary>Cancel look-at smoothing after teleports — no pan across intermediate tiles.</summary>
    public void SnapToTargetImmediate()
    {
        if (_target == null)
            return;

        _lookAt = LookAtPoint();
        _lerpLookAt = _lookAt;
        Quaternion rotation = Quaternion.Euler(_y, _x, 0f);
        float desiredDistance = IdealOrbitDistanceMeters();
        if (!_disableCollisionZoom && _collisionDetector != null)
        {
            _collisionDetector.DetectSphereCollision(
                _lerpLookAt,
                rotation,
                desiredDistance,
                L2CollisionRadiusMeters * WorldScale,
                L2TraceExtraMeters * WorldScale);
            desiredDistance = _collisionDetector.AdjustedDistance;
        }

        _currentDistance = desiredDistance;
        Vector3 adjustedPosition = _lerpLookAt + rotation * (Vector3.forward * -_currentDistance);
        if (!float.IsNaN(adjustedPosition.x))
            transform.SetPositionAndRotation(adjustedPosition, rotation);
    }

}
