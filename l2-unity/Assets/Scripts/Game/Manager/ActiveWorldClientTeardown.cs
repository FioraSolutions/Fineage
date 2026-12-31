using System.Threading;
using UnityEngine;

/// <summary>
/// Tears down spawned world entities and related timers when leaving in-world play (menu, zone-lobby restart, disconnect).
/// Safe to call repeatedly — an empty registry is a no-op aside from generation bump.
/// </summary>
public static class ActiveWorldClientTeardown
{
    /// <summary>
    /// Ends the active world client session on the Unity main thread (menu return, zone-lobby restart, disconnect).
    /// Login→zone <see cref="Fineage.Net.Contract.NetOpcode.Handoff"/> connect does not call this path.
    /// </summary>
    public static void Run(string reason)
    {
        if (!IsUnityMainThread())
        {
            Debug.LogError(
                "[World] ActiveWorldClientTeardown.Run('" + reason + "') must run on the Unity main thread.");
            return;
        }

        StorageNpc.getInstance().ClearKnownlist();

        WorldSessionGeneration.Bump();
        ZoneWireEntityRegistry.Clear();
        ZoneWireGenerationDropLog.Reset();
        ZoneWireGenerationGateApplyProbe.Reset();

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