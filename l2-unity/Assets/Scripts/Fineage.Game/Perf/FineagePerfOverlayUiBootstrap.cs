using UnityEngine;

public static class FineagePerfOverlayUiBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void InstallOverlayHost()
    {
        if (Object.FindAnyObjectByType<FineagePerfMetricsOverlayHost>() != null)
            return;

        var go = new GameObject(nameof(FineagePerfMetricsOverlayHost));
        go.hideFlags = HideFlags.HideAndDontSave;
        go.AddComponent<FineagePerfMetricsOverlayHost>();
    }
}