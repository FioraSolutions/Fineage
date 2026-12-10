using UnityEngine;

/// <summary>
/// Guarantees one <see cref="L2WorldWind"/> for the play session. A scene may author its
/// own tuned instance; when it does not, this creates the default so foliage never falls
/// back to "no global wind vector" (which shaders would read as zero and freeze the trees).
/// </summary>
public static class L2WorldWindBootstrap
{
    const string HostName = "L2WorldWind";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void EnsureRuntimeWind()
    {
        if (L2WorldWind.Instance != null)
            return;

        var host = new GameObject(HostName);
        host.AddComponent<L2WorldWind>();
        Object.DontDestroyOnLoad(host);
    }
}
