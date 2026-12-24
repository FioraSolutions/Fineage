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

    IEnumerator BootFromLoginScreen()
    {
        LoginPresentationGate.Reset();

        if (_tableInitializer == null)
        {
            Debug.LogError("[GameManager] TableInitializer missing — AppLifetimeScope failed to build.");
            LoginPresentationGate.MarkWorldReady();
            yield break;
        }

        _tableInitializer.LoadLoginEntryPhase();

        if (!LoadMenuScene())
        {
            float budget = LoginStartupFrameBudget.DefaultMillisecondsPerFrame;
            yield return _tableInitializer.LoadAllPhasesFramed(budget);
            LoginPresentationGate.MarkAccountLobbyReady();
            LoginPresentationGate.AllowPresentationAudio();
            LoginPresentationGate.MarkWorldReady();
            yield break;
        }

        float frameBudget = LoginStartupFrameBudget.DefaultMillisecondsPerFrame;
        yield return _tableInitializer.LoadAccountLobbyPhaseFramed(frameBudget);
        LoginPresentationGate.MarkAccountLobbyReady();

        yield return null;

        LoginPresentationGate.AllowPresentationAudio();

        yield return null;
        yield return null;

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
        yield return null;
        yield return _tableInitializer.LoadWorldPhaseFramed(budget);
        LoginPresentationGate.MarkWorldReady();
        _worldTablesCoroutine = null;
    }
}