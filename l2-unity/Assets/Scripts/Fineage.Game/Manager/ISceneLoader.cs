using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Lobby/world scene orchestration contract for App scope (#131).
/// Concrete <c>SceneLoader</c> stays ACS (streaming + UI packet bridges).
/// </summary>
public interface ISceneLoader
{
    string GameScene { get; }

    GameHudPreloadState GameHudPreloadState { get; }

    bool IsGameHudPreloadComplete { get; }

    void LoadMenu();

    void LoadSWMap();

    void CancelActiveWorldLoad();

    void SwitchScene(string sceneName, Action<AsyncOperation> onComplete);

    /// <summary>Waits only while an in-flight preload is running.</summary>
    IEnumerator WaitUntilGameHudPreloadComplete();
}