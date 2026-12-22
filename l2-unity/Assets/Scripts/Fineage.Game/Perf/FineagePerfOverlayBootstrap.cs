using UnityEngine;

public static class FineagePerfOverlayBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void InstallDriver()
    {
        if (Object.FindAnyObjectByType<FineageClientPerfDriver>() != null)
            return;

        var go = new GameObject(nameof(FineageClientPerfDriver));
        go.hideFlags = HideFlags.HideAndDontSave;
        go.AddComponent<FineageClientPerfDriver>();
    }
}