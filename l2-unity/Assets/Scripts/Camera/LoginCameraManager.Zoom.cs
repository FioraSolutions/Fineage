using System;
using UnityEngine;

public partial class LoginCameraManager : MonoBehaviour
{
    void RefreshDetailZoomPair(Camera bodyOrDetail)
    {
        if (bodyOrDetail == null)
        {
            _zoomBodyCamera = null;
            _detailZoomCamera = null;
            return;
        }

        if (bodyOrDetail.name == LobbyCameraHierarchy.HeadCameraName)
        {
            Transform parent = bodyOrDetail.transform.parent;
            if (parent == null)
            {
                throw new InvalidOperationException(
                    "[LoginCameraManager] Head camera '" + bodyOrDetail.name + "' has no parent body camera.");
            }

            Camera body = parent.GetComponent<Camera>();
            if (body == null)
            {
                throw new InvalidOperationException(
                    "[LoginCameraManager] Head camera parent '" + parent.name + "' has no Camera.");
            }

            _zoomBodyCamera = body;
            _detailZoomCamera = bodyOrDetail;
            return;
        }

        _zoomBodyCamera = bodyOrDetail;
        _detailZoomCamera = TryResolveDetailZoomCamera(bodyOrDetail);
    }

    Camera TryResolveDetailZoomCamera(Camera body)
    {
        Transform head = body.transform.Find(LobbyCameraHierarchy.HeadCameraName);
        if (head == null)
            return null;
        return head.GetComponent<Camera>();
    }

    Camera RequireDetailZoomCameraForActive()
    {
        if (_activeCamera == null)
        {
            throw new InvalidOperationException(
                "[LoginCameraManager] ZoomIn: no active lobby camera.");
        }

        if (_detailZoomCamera != null && _zoomBodyCamera == _activeCamera)
            return _detailZoomCamera;

        Camera head = TryResolveDetailZoomCamera(_activeCamera);
        if (head == null)
        {
            throw new InvalidOperationException(
                "[LoginCameraManager] detail zoom camera missing under active '" + _activeCamera.name
                + "' path=" + BuildTransformPath(_activeCamera.transform)
                + " — expected child '" + LobbyCameraHierarchy.HeadCameraName + "'.");
        }

        _zoomBodyCamera = _activeCamera;
        _detailZoomCamera = head;
        return head;
    }

    static string BuildTransformPath(Transform t)
    {
        if (t == null)
            return "<null>";
        string path = t.name;
        while (t.parent != null)
        {
            t = t.parent;
            path = t.name + "/" + path;
        }

        return path;
    }
}