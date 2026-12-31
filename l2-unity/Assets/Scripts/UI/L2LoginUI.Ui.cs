using System;
using System.Collections.Generic;
using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.SceneManagement;
using VContainer;

public partial class L2LoginUI : L2UI
{
    System.Collections.IEnumerator ShowLoginWhenReady()
    {
        // The Menu scene and its UI load before the additive account lobby. Do
        // not expose the login over the Menu camera's empty clear colour.
        for (int i = 0; i < 3600; i++)
        {
            Scene lobby = SceneManager.GetSceneByName(LobbyMapInterludeContract.AdditiveLobbySceneName);
            if (lobby.IsValid() && lobby.isLoaded && LoginPacketServices.LoginCamera != null)
                break;
            yield return null;
        }

        // AddWindow builds via coroutine — wait until LoginWindow visual exists.
        yield return LoginStartupRunner.WaitUntilPresentationAudioAllowed();

        for (int i = 0; i < 120; i++)
        {
            var login = LoginWin;
            if (login != null && login.gameObject != null)
            {
                AppFlow.MarkFrontEndLoginUiReady();
                while (!AppFlow.TryRevealFrontEnd(force: LoginPresentationGate.HasStartupFailed))
                    yield return null;

                if (AppFlow.CurrentPhase == AppFlow.Phase.CharSelect
                    || AppFlow.CurrentPhase == AppFlow.Phase.CharCreation
                    || AppFlow.CurrentPhase == AppFlow.Phase.WorldLoading
                    || AppFlow.CurrentPhase == AppFlow.Phase.World)
                {
                    yield break;
                }

                login.ShowWindow();
                if (LoginPresentationGate.HasStartupFailed)
                {
                    login.ShowErrorText(LoginPresentationGate.StartupFailureReason);
                    yield break;
                }
                LoginForestMusic.Play();
                yield break;
            }
            yield return null;
        }

        Debug.LogError("[L2LoginUI] LoginWindow was not created; login cannot be shown");
    }

    public void ShowServerSelectWindow() {
        LoginWin.HideWindow();
        LicenseWin.HideWindow();
        ServerWin.ShowWindow();
    }

    public void ShowLicenseWindow() {
        LoginWin.HideWindow();
        LicenseWin.ShowWindow();
        ServerWin.HideWindow();
        LicenseWin.DevAutoAgreeIfEnabled();
    }

    public virtual void PrepareCharSelectTransition()
    {
        LoginWin.HideWindow();
        CharCreateWin.HideWindow();
        CharCreateWin.ReleaseCreatePawns();
    }

    public virtual void RevealCharSelectWindow()
    {
        LoginWin.ShowErrorText("");
        ServerWin.HideWindow();
        CharSelectWin.ShowWindow();
        LoginForestMusic.PlayCharSelect();
    }

    public void ShowCharSelectWindow()
    {
        PrepareCharSelectTransition();
        RevealCharSelectWindow();
    }

    public virtual void ShowLoginWindow() {
        CharSelectWin.HideWindow();
        LoginWin.ShowWindow();
        CharCreateWin.HideWindow();
        CharSelectWin.HideWindow();
        LicenseWin.HideWindow();
        ServerWin.HideWindow();
        LoginForestMusic.PlayLogin();
    }

    public void ShowCharCreationWindow() {
        CharSelectWin.HideWindow();
        CharCreateWin.Init();
        CharCreateWin.ShowWindow();
        LoginForestMusic.PlayCharCreate();
    }

    public void SetCharTemplations(List<PlayerTemplates> playerTemplates)
    {
        CharCreateWin.Clear();
        CharCreateWin.SetPlayerTemplates(playerTemplates);
    }

    public void ShowCharCreationError(string text)
    {
        CharCreateWin.SetlabelError(text);
    }
}
