using UnityEngine;

public sealed partial class NetSession : MonoBehaviour
{
    static bool _applicationQuittingHookRegistered;

    /// <summary>
    /// <see cref="Application.quitting"/> runs before deferred <see cref="Object.Destroy"/> (including play mode exit).
    /// Synchronously destroy the bound session host so <see cref="OnDestroy"/> →
    /// <see cref="AudioService.EndZoneSessionOnNetTeardown"/> runs while <see cref="AudioService"/> is still alive.
    /// Idempotent; composition root calls once after binding the session host.
    /// </summary>
    public static void RegisterApplicationQuittingTeardown()
    {
        if (_applicationQuittingHookRegistered)
            return;
        _applicationQuittingHookRegistered = true;
        Application.quitting += SynchronizeDestroyBoundHostOnApplicationQuitting;
    }

    static void SynchronizeDestroyBoundHostOnApplicationQuitting()
    {
        NetSession session = NetworkingPacketServices.BoundSession;
        if (!session)
            return;
        Object.DestroyImmediate(session.gameObject);
    }
}