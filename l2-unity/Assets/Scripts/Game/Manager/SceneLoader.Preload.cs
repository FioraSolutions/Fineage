using System;
using System.Collections;
using UnityEngine;

public partial class SceneLoader
{
    public GameHudPreloadState GameHudPreloadState { get; private set; } = GameHudPreloadState.NotStarted;

    public bool IsGameHudPreloadComplete => GameHudPreloadState == GameHudPreloadState.Complete;

    public IEnumerator WaitUntilGameHudPreloadComplete()
    {
        while (GameHudPreloadState == GameHudPreloadState.InProgress)
            yield return null;
    }

    void CancelGameHudPreload()
    {
        GameHudPreloadState = GameHudPreloadState.NotStarted;
    }
}