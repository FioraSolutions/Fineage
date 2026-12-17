using System;
using UnityEngine;

/// <summary>
/// Keeps a root DDOL listener object aligned with the active camera without parenting into a scene
/// (parenting would drop the object from DontDestroyOnLoad and destroy it on scene unload).
/// </summary>
public sealed class ListenerCameraFollower : MonoBehaviour
{
    Camera _target;

    public void Bind(Camera camera)
    {
        if (camera == null)
            throw new InvalidOperationException(
                "ListenerCameraFollower.Bind: target camera is required but was null; host="
                + gameObject.name);
        _target = camera;
        SnapToTarget();
    }

    public void ClearTarget()
    {
        _target = null;
    }

    void LateUpdate()
    {
        SnapToTarget();
    }

    void SnapToTarget()
    {
        if (_target == null)
            return;
        Transform source = _target.transform;
        transform.SetPositionAndRotation(source.position, source.rotation);
    }
}