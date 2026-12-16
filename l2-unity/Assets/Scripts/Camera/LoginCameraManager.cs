using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;
using System.Collections;

public partial class LoginCameraManager : MonoBehaviour
{
    private Dictionary<string, Camera> cameras = new Dictionary<string, Camera>();

    private Camera _activeCamera;

    /// <summary>Body camera whose Head child is <see cref="_detailZoomCamera"/>.</summary>
    [SerializeField] private Camera _zoomBodyCamera;

    /// <summary>Explicit detail / face zoom camera paired with <see cref="_zoomBodyCamera"/>.</summary>
    [SerializeField] private Camera _detailZoomCamera;

    public bool IsDetailZoomActive =>
        _activeCamera != null && _detailZoomCamera != null && _activeCamera == _detailZoomCamera;

    private static LoginCameraManager _instance;
    [Obsolete("Use [Inject] / PacketServices instead")]
    public static LoginCameraManager Instance { get { return _instance; } }









    /// <summary>
    /// Only login/char-select cameras. Never touch gameplay <see cref="CameraController"/> —
    /// <c>Camera.main</c> can be the world camera while Game is preloaded.
    /// </summary>


    /// <summary>
    /// Menu scene often has no ThirdPersonListener; FMOD still needs a StudioListener
    /// or RuntimeManager spams the console on login.
    /// </summary>


}
