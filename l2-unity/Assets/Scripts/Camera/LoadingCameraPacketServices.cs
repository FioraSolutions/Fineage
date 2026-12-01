using UnityEngine;

/// <summary>
/// Disables the Menu/Game <c>LoadingCamera</c> so it cannot sit over lobby or world.
/// Call sites were added with the login-forest parity work; this seam owns the stop.
/// </summary>
public static class LoadingCameraPacketServices
{
    const string CameraName = "LoadingCamera";

    public static void Stop()
    {
        Camera[] cameras = Object.FindObjectsByType<Camera>(FindObjectsSortMode.None);
        for (int i = 0; i < cameras.Length; i++)
        {
            Camera cam = cameras[i];
            if (cam != null && cam.enabled && cam.name == CameraName)
                cam.enabled = false;
        }
    }
}