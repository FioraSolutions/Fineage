using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;

public partial class SceneLoader
{
    private IEnumerator WaitGameUiBuilt()
    {
        yield return WaitGameUiBuiltWithAttempt(
            AppFlow.CurrentWorldEntryAttemptId,
            Time.realtimeSinceStartup + 8f,
            _ => { });
    }

    IEnumerator WaitGameUiBuiltWithAttempt(int attemptId, float deadline, System.Action<bool> setResult)
    {
        while (Time.realtimeSinceStartup < deadline)
        {
            if (attemptId != 0 && !AppFlow.IsWorldEntryAttemptCurrent(attemptId))
            {
                setResult(false);
                yield break;
            }

            L2GameUI ui = GetGameUi();
            if (ui != null && ui.AreWindowsReady())
            {
                setResult(true);
                yield break;
            }

            yield return null;
        }

        Debug.LogError("[SceneLoader] Game UI windows were not ready before timeout.");
        setResult(false);
    }

    private void SetGameHudVisible(bool visible)
    {
        L2GameUI ui = GetGameUi();
        if (ui != null)
        {
            ui.SetHudVisible(visible);
        }
    }

    private static L2GameUI GetGameUi()
    {
        if (SystemUIPacketServices.Ui != null)
        {
            return SystemUIPacketServices.Ui;
        }

        return FindFirstObjectByType<L2GameUI>(FindObjectsInactive.Include);
    }

    private static bool IsGameUiRoot(GameObject root)
    {
        return root != null && root.GetComponentInChildren<L2GameUI>(true) != null;
    }

    private static bool IsLoginUiRoot(GameObject root)
    {
        return root != null && root.GetComponentInChildren<L2LoginUI>(true) != null;
    }

    private static bool IsSceneCatalogRoot(GameObject root)
    {
        return root != null && root.name == "Prefabs";
    }
}
