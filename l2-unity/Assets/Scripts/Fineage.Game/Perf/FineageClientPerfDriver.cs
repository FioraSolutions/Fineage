using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Runtime tick + hotkeys for shared perf metrics service.</summary>
public sealed class FineageClientPerfDriver : MonoBehaviour
{
    const float OverlayRefreshSeconds = 0.33f;

    float _overlayRefreshTimer;

    void Awake()
    {
        DontDestroyOnLoad(gameObject);
        hideFlags = HideFlags.HideAndDontSave;

        var toggle = new FineagePerfOverlayToggle
        {
            Visible = FineagePerfOverlaySettings.BootstrapOverlayVisible,
        };

        var service = new FineageClientPerfService(overlayToggle: toggle)
        {
            LoggingEnabled = FineagePerfOverlaySettings.BootstrapLoggingEnabled,
        };

        if (service.LoggingEnabled)
        {
            string path = L2DiagPaths.DiagFile("client-perf.txt");
            if (!string.IsNullOrEmpty(path))
                service.ConfigureLogger(new FineageRotatingTextLog(path, 3 * 1024 * 1024, 8));
        }

        FineageClientPerfService.Install(service);
    }

    void OnDestroy() => FineageClientPerfService.Uninstall();

    void Update()
    {
        FineageClientPerfService service = FineageClientPerfService.Shared;
        if (service == null)
            return;

        HandleHotkeys(service);

        if (!service.IsActive)
            return;

        service.Tick(Time.unscaledDeltaTime);

        if (!service.OverlayToggle.Visible)
            return;

        _overlayRefreshTimer -= Time.unscaledDeltaTime;
        if (_overlayRefreshTimer > 0f)
            return;

        _overlayRefreshTimer = OverlayRefreshSeconds;
        FineageClientPerfOverlayHostRegistry.NotifyRefresh(service.Latest);
    }

    static void HandleHotkeys(FineageClientPerfService service)
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        bool ctrl = keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed;
        bool alt = keyboard.leftAltKey.isPressed || keyboard.rightAltKey.isPressed;
        bool shift = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
        if (FineagePerfOverlayToggleHotkey.ShouldToggleOverlayThisFrame(
                keyboard.f11Key.wasPressedThisFrame, ctrl, alt, shift))
        {
            service.OverlayToggle.Toggle();
            FineageClientPerfOverlayHostRegistry.NotifyRefresh(service.Latest);
        }
        if (keyboard.pKey.wasPressedThisFrame && ctrl && shift)
        {
            if (!service.LoggingEnabled)
            {
                service.LoggingEnabled = true;
                string path = L2DiagPaths.DiagFile("client-perf.txt");
                if (!string.IsNullOrEmpty(path))
                    service.ConfigureLogger(new FineageRotatingTextLog(path, 3 * 1024 * 1024, 8));
            }

            service.DumpHistoryToLog();
        }
    }
}