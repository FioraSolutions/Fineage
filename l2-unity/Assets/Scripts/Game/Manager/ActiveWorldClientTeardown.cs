using System.Threading;
using UnityEngine;

/// <summary>
/// Tears down spawned world entities and related timers when leaving in-world play (menu, zone-lobby restart, disconnect).
/// Safe to call repeatedly when <paramref name="tearDownEntities"/> is true — an empty registry is a no-op aside from generation bump.
/// </summary>
public static class ActiveWorldClientTeardown
{
    /// <summary>
    /// Ends the active world client session on the Unity main thread.
    /// Callers must pass <paramref name="tearDownEntities"/> explicitly: LoadMenu, restart, and disconnect always pass true.
    /// Only a real keep-world handoff passes false (no session end, no generation bump, no spawn-cancel clears).
    /// </summary>
    public static void Run(string reason, bool tearDownEntities)
    {
        if (!IsUnityMainThread())
        {
            Debug.LogError(
                "[World] ActiveWorldClientTeardown.Run('" + reason + "') must run on the Unity main thread.");
            return;
        }

        if (!tearDownEntities)
            return;

        StorageNpc.getInstance().ClearKnownlist();

        WorldSessionGeneration.Bump();

        World world = GamePacketServices.GameWorld;
        if (world != null)
            world.TeardownActiveWorldEntities(reason);
        else
            SpawnFrameBudget.ClearAllCancelled();
    }

    static int _mainThreadId = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void CaptureUnityMainThreadIdAtRuntime()
    {
        _mainThreadId = Thread.CurrentThread.ManagedThreadId;
    }

#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
    static void CaptureUnityMainThreadIdInEditor()
    {
        _mainThreadId = Thread.CurrentThread.ManagedThreadId;
    }
#endif

    static bool IsUnityMainThread()
    {
        return _mainThreadId >= 0 && Thread.CurrentThread.ManagedThreadId == _mainThreadId;
    }
}