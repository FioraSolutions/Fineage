using VContainer;

/// <summary>
/// Gameplay camera access with [Inject] wiring and container/live fallback (#131).
/// </summary>
public static class CameraPacketServices
{
    private static CameraController _camera;

    public static void Bind(CameraController camera = null)
    {
        if (camera != null)
            _camera = camera;
    }

    public static CameraController Controller =>
        _camera != null
            ? _camera
            : PacketServicesGameResolve.ResolveIfRegistered<CameraController>() ?? LegacyCameraInstance();

#pragma warning disable CS0618 // Locator fallback until all call sites are [Inject]
    static CameraController LegacyCameraInstance() => CameraController.Instance;
#pragma warning restore CS0618
}
