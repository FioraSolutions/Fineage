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

    /// <summary>
    /// Detail (face) camera of a char-create gender body camera: its single child camera.
    /// Looked up by structure, not by name — in Cameras.prefab the Orc Fighter Female detail camera is named "Female".
    /// </summary>
    static Camera DetailCameraOf(Camera body)
    {
        Transform t = body.transform;
        Camera found = null;
        for (int i = 0; i < t.childCount; i++)
        {
            Camera c = t.GetChild(i).GetComponent<Camera>();
            if (c == null)
                continue;
            if (found != null)
            {
                throw new InvalidOperationException(
                    "[LoginCameraManager] lobby camera '" + CameraPath(t) + "' has more than one child camera; detail zoom is ambiguous.");
            }

            found = c;
        }

        return found;
    }

    /// <summary>Body camera whose detail camera is <paramref name="camera"/>, or null when camera is not a detail view.</summary>
    static Camera BodyCameraOf(Camera camera)
    {
        Transform parent = camera.transform.parent;
        if (parent == null)
            return null;
        Camera body = parent.GetComponent<Camera>();
        if (body == null)
            return null;
        // Gender body cameras sit under Fighter/Mystic, which sit under the race camera.
        Transform grand = parent.parent;
        if (grand == null || grand.GetComponent<Camera>() == null)
            return null;
        Transform great = grand.parent;
        if (great == null || great.GetComponent<Camera>() == null)
            return null;
        return body;
    }

    /// <summary>True when the active lobby camera is a char-create face (detail) camera.</summary>
    public bool IsDetailZoomActive => _activeCamera != null && BodyCameraOf(_activeCamera) != null;

    public void ZoomIn() {
        if (_activeCamera == null)
        {
            throw new InvalidOperationException("[LoginCameraManager] ZoomIn: no active lobby camera.");
        }

        if (IsDetailZoomActive)
            return;

        Camera detail = DetailCameraOf(_activeCamera);
        if (detail == null)
        {
            throw new InvalidOperationException(
                "[LoginCameraManager] ZoomIn: active lobby camera '" + CameraPath(_activeCamera.transform)
                + "' has no detail (face) child camera.");
        }

        SwitchCamera(detail);
    }

    public void ZoomOut() {
        if (_activeCamera == null)
        {
            throw new InvalidOperationException("[LoginCameraManager] ZoomOut: no active lobby camera.");
        }

        Camera body = BodyCameraOf(_activeCamera);
        if (body == null)
            return;

        SwitchCamera(body);
    }

    static string CameraPath(Transform t)
    {
        string path = t.name;
        while (t.parent != null)
        {
            t = t.parent;
            path = t.name + "/" + path;
        }

        return path;
    }
}
