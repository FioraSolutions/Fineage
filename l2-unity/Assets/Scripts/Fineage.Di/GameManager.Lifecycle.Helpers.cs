using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

public partial class GameManager : MonoBehaviour, IGameManager
{
    [Inject]
    void WireLobbyFlow(ILobbySession lobbyFlow)
    {
        _lobbyFlow = lobbyFlow;
        _lobbyFlow.Attach(this);
    }

    bool LoadMenuScene()
    {
        if (_sceneLoader == null)
        {
            Debug.LogError("[GameManager] ISceneLoader missing — AppLifetimeScope.RegisterSceneLoader did not register SceneLoader.");
            return false;
        }
        _sceneLoader.LoadMenu();
        return true;
    }

    private void Start()
    {
        StartCoroutine(BootFromLoginScreen());
    }

    void OnDestroy()
    {
        LobbyRosterLoginWarmup.Cancel();
        LobbyRosterWorkHost.ClearHostIf(this);
    }

    IEnumerator BootFromLoginScreen()
    {
        LoginPresentationGate.Reset();
        AppFlow.Reset();
        AppFlow.EnterFrontEndLoading();

        if (_tableInitializer == null)
        {
            Debug.LogError("[GameManager] TableInitializer missing — AppLifetimeScope failed to build.");
            LoginPresentationGate.MarkStartupFailed("TableInitializer missing");
            yield break;
        }

        _tableInitializer.LoadLoginEntryPhase();
        if (LoginPresentationGate.HasStartupFailed)
            yield break;

        if (!LoadMenuScene())
        {
            float budget = LoginStartupFrameBudget.DefaultMillisecondsPerFrame;
            yield return _tableInitializer.LoadAllPhasesFramed(budget);
            if (!LoginPresentationGate.HasStartupFailed)
            {
                LoginPresentationGate.MarkAccountLobbyReady();
                LobbyRosterWorkHost.EnsureHost(this);
                LobbyRosterLoginWarmup.TryStartOnAccountLobbyReady(this);
                LoginPresentationGate.AllowPresentationAudio();
                LoginPresentationGate.MarkWorldReady();
            }

            yield break;
        }

        float frameBudget = LoginStartupFrameBudget.DefaultMillisecondsPerFrame;
        yield return _tableInitializer.LoadAccountLobbyPhaseFramed(frameBudget);
        if (!LoginPresentationGate.HasStartupFailed)
        {
            LoginPresentationGate.MarkAccountLobbyReady();
            LobbyRosterWorkHost.EnsureHost(this);
            LobbyRosterLoginWarmup.TryStartOnAccountLobbyReady(this);
        }

        yield return null;

        if (!LoginPresentationGate.HasStartupFailed)
            LoginPresentationGate.AllowPresentationAudio();

        yield return LoginOpeningPresentation.WaitUntilOpeningPresentationComplete();

        if (_worldTablesCoroutine != null)
            StopCoroutine(_worldTablesCoroutine);
        _worldTablesCoroutine = StartCoroutine(LoadWorldTablesInBackground());

        string account;
        string password;
        if (FineageLaunchArgs.TryGetAutoLogin(out account, out password))
            StartCoroutine(AutoLoginFromArgs(account, password));
    }

    IEnumerator LoadWorldTablesInBackground()
    {
        float budget = LoginStartupFrameBudget.DefaultMillisecondsPerFrame;
        yield return _tableInitializer.LoadWorldPhaseFramed(budget);
        if (!LoginPresentationGate.HasStartupFailed)
            LoginPresentationGate.MarkWorldReady();
        _worldTablesCoroutine = null;
    }
}