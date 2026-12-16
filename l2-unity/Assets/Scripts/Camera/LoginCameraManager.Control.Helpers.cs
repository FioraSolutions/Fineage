using System;
using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public partial class LoginCameraManager : MonoBehaviour
{
    private void UpdateListenerPosition() {
        if (_activeCamera == null)
            return;

        EnsureStudioListener(_activeCamera);

        var listener = AudioPacketServices.Listener;
        if (listener == null)
            return;

        listener.transform.position = _activeCamera.transform.position;
        listener.Cam = _activeCamera.gameObject;
    }

    static void EnsureStudioListener(Camera cam)
    {
        if (cam == null)
            return;
        StudioListenerLifecycle.Attach(cam);
        AudioListenerLifecycle.Attach(cam);
    }

    public void ZoomIn()
    {
        Camera detail = RequireDetailZoomCameraForActive();
        SwitchCamera(detail);
    }

    public void ZoomOut()
    {
        if (_activeCamera == null)
        {
            throw new InvalidOperationException(
                "[LoginCameraManager] ZoomOut: no active lobby camera.");
        }

        if (_zoomBodyCamera == null)
        {
            throw new InvalidOperationException(
                "[LoginCameraManager] ZoomOut: body camera unknown for active '" + _activeCamera.name
                + "' path=" + BuildTransformPath(_activeCamera.transform) + "'.");
        }

        SwitchCamera(_zoomBodyCamera);
    }
}
