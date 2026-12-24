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

    /// <summary>Waits while an in-flight Game.unity world load is running.</summary>
    IEnumerator WaitUntilGameHudPreloadComplete();

    /// <summary>Waits until <see cref="LoadSWMap"/> has finished (success or cancel).</summary>
    IEnumerator WaitUntilActiveWorldLoadComplete();
}