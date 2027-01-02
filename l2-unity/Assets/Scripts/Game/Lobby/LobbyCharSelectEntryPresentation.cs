using UnityEngine;

/// <summary>
/// Char-select entry: hall camera before UI, server-select lock while roster builds, entry generation guards (#3182).
/// </summary>
public static class LobbyCharSelectEntryPresentation
{
    public const string LoadingCharactersKey = "ui.lobby.loading_characters";

    static string DefaultRosterWaitMessage => L10n.Get(LoadingCharactersKey);

    static int s_entryEpoch;
    static int s_activeEntryGeneration;
    static int s_revealedEntryGeneration;

    public static int ActiveEntryGeneration => s_activeEntryGeneration;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnSubsystemRegistration()
    {
        s_entryEpoch = 0;
        s_activeEntryGeneration = 0;
        s_revealedEntryGeneration = 0;
    }

    /// <summary>Starts a new char-select entry; invalidates callbacks from prior entries.</summary>
    public static int BeginCharSelectEntry()
    {
        BumpEntryEpoch();
        s_activeEntryGeneration = s_entryEpoch;
        s_revealedEntryGeneration = 0;
        return s_activeEntryGeneration;
    }

    public static void InvalidateActiveEntry()
    {
        s_activeEntryGeneration = 0;
        s_revealedEntryGeneration = 0;
        BumpEntryEpoch();
        LobbyCharSelectHallPresentation.CancelHallWatchdog();
        ServerSelectWindow serverSelect = LoginPacketServices.ServerSelect;
        serverSelect?.ClearCharSelectEntryLock();
    }

    public static bool IsEntryCurrent(int entryGeneration) =>
        entryGeneration > 0 && entryGeneration == s_activeEntryGeneration;

    /// <summary>After <see cref="GameManager.OnAuthAllowed"/> state is set.</summary>
    public static void ContinueAfterAuthAllowed(int entryGeneration, bool deferHallForRosterBuild)
    {
        if (!IsEntryCurrent(entryGeneration))
            return;

        if (deferHallForRosterBuild)
        {
            LockServerSelectForRosterWait();
            LobbyCharSelectHallPresentation.ScheduleCharSelectHallWatchdogIfNeeded(entryGeneration);
            return;
        }

        TryCompleteEntry(entryGeneration);
    }

    public static void OnRosterBuildFinished(int entryGeneration)
    {
        if (!IsEntryCurrent(entryGeneration))
            return;

        TryCompleteEntry(entryGeneration);
    }

    /// <summary>Mid-build container wait — hall only, no UI reveal (#2804).</summary>
    public static void TryEarlyHallSwitchForContainerWait(int entryGeneration)
    {
        if (!IsEntryCurrent(entryGeneration))
            return;

        LobbyCharSelectHallPresentation.TrySwitchToCharSelectHall();
    }

    public static void OnHallWatchdogExpired(int entryGeneration)
    {
        if (!IsEntryCurrent(entryGeneration))
            return;

        TryCompleteEntry(entryGeneration);
    }

    public static void TryCompleteEntry(int entryGeneration)
    {
        if (!IsEntryCurrent(entryGeneration))
            return;

        if (s_revealedEntryGeneration == entryGeneration)
            return;

        if (!LobbyCharSelectHallPresentation.TrySwitchToCharSelectHall())
        {
            FailCharSelectEntryToLogin(
                entryGeneration,
                "Could not open the character hall. Please log in again.");
            return;
        }

        RevealCharSelectUiOnce(entryGeneration);
    }

    static void RevealCharSelectUiOnce(int entryGeneration)
    {
        if (!IsEntryCurrent(entryGeneration))
            return;

        if (s_revealedEntryGeneration == entryGeneration)
            return;

        L2LoginUI ui = LoginPacketServices.Ui;
        if (ui == null)
        {
            Debug.LogError(
                "[LobbyCharSelectEntryPresentation] L2LoginUI missing — cannot reveal character select.");
            FailCharSelectEntryToLogin(entryGeneration, "Login UI is unavailable. Please restart the client.");
            return;
        }

        s_revealedEntryGeneration = entryGeneration;
        ui.RevealCharSelectWindow();
    }

    static void FailCharSelectEntryToLogin(int entryGeneration, string userMessage)
    {
        if (!IsEntryCurrent(entryGeneration))
            return;

        Debug.LogError("[LobbyCharSelectEntryPresentation] " + userMessage);

        InvalidateActiveEntry();

        LoginCameraManager camera = LoginPacketServices.LoginCamera;
        if (camera != null)
            camera.SwitchCamera("Login");

        L2LoginUI ui = LoginPacketServices.Ui;
        if (ui != null)
        {
            ui.PrepareCharSelectTransition();
            ui.ShowLoginWindow();
            if (LoginPacketServices.LoginWindow != null)
                LoginPacketServices.LoginWindow.ShowErrorText(userMessage);
        }

        GameManager gm = GameManager.Instance;
        if (gm != null)
            gm.GameState = GameState.LOGIN_SCREEN;
    }

    static void LockServerSelectForRosterWait()
    {
        ServerSelectWindow serverSelect = LoginPacketServices.ServerSelect;
        if (serverSelect == null || !serverSelect.IsWindowVisible)
            return;

        serverSelect.SetCharSelectEntryLock(true, DefaultRosterWaitMessage);
    }

    static void BumpEntryEpoch()
    {
        if (s_entryEpoch == int.MaxValue)
            s_entryEpoch = 0;
        s_entryEpoch++;
    }
}