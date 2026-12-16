using System;
using UnityEngine;

public partial class LoginCameraManager : MonoBehaviour
{
    void RefreshDetailZoomPair(Camera bodyOrDetail)
    {
        if (bodyOrDetail == null)
        {
            throw new InvalidOperationException(
                "[LoginCameraManager] RefreshDetailZoomPair: camera argument is null.");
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
        _detailZoomCamera = ResolveDetailZoomCamera(bodyOrDetail);
    }

    /// <summary>
    /// Returns Head child for gender body cameras; null for views without face zoom (documented in <see cref="LobbyCameraHierarchy"/>).
    /// </summary>
    Camera ResolveDetailZoomCamera(Camera body)
    {
        Transform head = body.transform.Find(LobbyCameraHierarchy.HeadCameraName);
        if (head == null)
        {
            if (IsGenderBodyCamera(body))
            {
                throw new InvalidOperationException(
                    "[LoginCameraManager] gender body camera '" + body.name + "' missing child '"
                    + LobbyCameraHierarchy.HeadCameraName + "' path=" + BuildTransformPath(body.transform));
            }

            return null;
        }

        Camera headCamera = head.GetComponent<Camera>();
        if (headCamera == null)
        {
            throw new InvalidOperationException(
                "[LoginCameraManager] '" + LobbyCameraHierarchy.HeadCameraName + "' under '" + body.name
                + "' has no Camera component path=" + BuildTransformPath(body.transform));
        }

        return headCamera;
    }

    static bool IsGenderBodyCamera(Camera camera)
    {
        if (camera == null)
            return false;
        string name = camera.name;
        return name == LobbyCameraHierarchy.MaleChildName || name == LobbyCameraHierarchy.FemaleChildName;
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

        Camera head = ResolveDetailZoomCamera(_activeCamera);
        if (head == null)
        {
            throw new InvalidOperationException(
                "[LoginCameraManager] ZoomIn not available on active '" + _activeCamera.name
                + "' path=" + BuildTransformPath(_activeCamera.transform)
                + " — face zoom requires a gender body camera with child '"
                + LobbyCameraHierarchy.HeadCameraName + "'.");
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