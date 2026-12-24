using System.Collections;
using UnityEngine;

/// <summary>
/// Char-select hall camera: gated on <see cref="GameState.CHAR_SELECT"/> with a failsafe watchdog.
/// </summary>
public static class LobbyCharSelectHallPresentation
{
    public const float CharSelectHallWatchdogSeconds = 10f;

    static bool s_watchdogActive;
    static LobbyRosterWorkHost.Handle s_watchdogHandle;
    static bool s_loggedMissingLoginCamera;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnSubsystemRegistration()
    {
        s_watchdogActive = false;
        s_watchdogHandle = default;
        s_loggedMissingLoginCamera = false;
    }

    public static void TrySwitchToCharSelectHall()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || !LobbyCharSelectHallGate.ShouldPresentCharSelectHall(gm.GameState))
            return;

        LoginCameraManager camera = LoginPacketServices.LoginCamera;
        if (camera == null)
        {
            if (!s_loggedMissingLoginCamera)
            {
                s_loggedMissingLoginCamera = true;
                Debug.LogError(
                    "[LobbyCharSelectHallPresentation] LoginCameraManager missing — cannot show character hall.");
            }

            return;
        }

        s_loggedMissingLoginCamera = false;
        if (camera.IsCharSelectCameraActive())
            return;

        camera.SwitchCamera("CharSelect");
        CancelHallWatchdog();
    }

    public static void ScheduleCharSelectHallWatchdogIfNeeded()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || !LobbyCharSelectHallGate.ShouldPresentCharSelectHall(gm.GameState))
            return;

        LoginCameraManager camera = LoginPacketServices.LoginCamera;
        if (camera != null && camera.IsCharSelectCameraActive())
            return;

        if (s_watchdogActive)
            return;

        if (!LobbyRosterWorkHost.TryStartOnBoundHost(RunHallWatchdog(), out LobbyRosterWorkHost.Handle started))
            return;

        s_watchdogActive = true;
        s_watchdogHandle = started;
    }

    public static void NotifyRosterBuildFinished(int buildGeneration, bool generationStillCurrent)
    {
        CancelHallWatchdog();
        if (!generationStillCurrent)
            return;
        TrySwitchToCharSelectHall();
    }

    static IEnumerator RunHallWatchdog()
    {
        try
        {
            float deadline = Time.realtimeSinceStartup + CharSelectHallWatchdogSeconds;
            while (Time.realtimeSinceStartup < deadline)
            {
                GameManager gm = GameManager.Instance;
                if (gm == null || !LobbyCharSelectHallGate.ShouldPresentCharSelectHall(gm.GameState))
                    yield break;

                LoginCameraManager camera = LoginPacketServices.LoginCamera;
                if (camera != null && camera.IsCharSelectCameraActive())
                    yield break;

                yield return null;
            }

            GameManager gmTimeout = GameManager.Instance;
            LoginCameraManager camTimeout = LoginPacketServices.LoginCamera;
            if (gmTimeout != null
                && LobbyCharSelectHallGate.ShouldPresentCharSelectHall(gmTimeout.GameState)
                && camTimeout != null
                && !camTimeout.IsCharSelectCameraActive())
            {
                Debug.LogError(
                    "[LobbyCharSelectHallPresentation] CharSelect hall camera watchdog fired after "
                    + CharSelectHallWatchdogSeconds
                    + "s — roster presentation did not switch the hall camera (coroutine stopped without finally, build never started, or presentation still in flight). Forcing hall camera.");
                TrySwitchToCharSelectHall();
            }
        }
        finally
        {
            s_watchdogActive = false;
            s_watchdogHandle = default;
        }
    }

    static void CancelHallWatchdog()
    {
        if (s_watchdogHandle.IsValid)
            LobbyRosterWorkHost.Stop(s_watchdogHandle);
        s_watchdogActive = false;
        s_watchdogHandle = default;
    }
}