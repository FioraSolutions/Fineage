using System.Threading;
using UnityEngine;

/// <summary>
/// Tears down spawned world entities and related timers when leaving in-world play (menu, zone-lobby restart, disconnect).
/// Idempotent within one world-session end: safe from both <see cref="NetSession.ResetActiveWorldClientState"/> and <see cref="SceneLoader.LoadMenu"/>.
/// </summary>
public static class ActiveWorldClientTeardown
{
    static bool _sessionEndBegun;
    static bool _entitiesTeardownCompleted;

    /// <summary>Call when a new EnterWorld session is allowed to spawn entities again.</summary>
    public static void NotifyWorldSessionResumed()
    {
        _sessionEndBegun = false;
        _entitiesTeardownCompleted = false;
    }

    /// <summary>
    /// Ends the active world client session on the Unity main thread. When <paramref name="tearDownEntities"/> is false,
    /// only session-generation / cancel state is advanced (keep-world paths must not destroy live entities).
    /// </summary>
    public static void Run(string reason, bool tearDownEntities = true)
    {
        if (!IsUnityMainThread())
        {
            Debug.LogError(
                "[World] ActiveWorldClientTeardown.Run('" + reason + "') must run on the Unity main thread.");
            return;
        }

        if (tearDownEntities && ShouldSkipEntityTeardownForKeepWorldHandoff())
        {
            tearDownEntities = false;
        }

        BeginSessionEndIfNeeded();

        if (tearDownEntities)
            StorageNpc.getInstance().ClearKnownlist();

        if (!tearDownEntities || _entitiesTeardownCompleted)
            return;

        World world = GamePacketServices.GameWorld;
        if (world == null)
        {
            _entitiesTeardownCompleted = true;
            return;
        }

        world.TeardownActiveWorldEntities(reason);
        _entitiesTeardownCompleted = true;
    }

    static void BeginSessionEndIfNeeded()
    {
        if (_sessionEndBegun)
            return;

        WorldSessionGeneration.Bump();
        SpawnFrameBudget.ClearAllCancelled();
        _sessionEndBegun = true;
    }

    static bool ShouldSkipEntityTeardownForKeepWorldHandoff()
    {
        NetSession session = NetSession.TryGetBound();
        if (session == null || !session.HandoffConnectInFlight)
            return false;

        GameManager manager = GamePacketServices.Manager;
        return manager != null && manager.WorldSpawnReady;
    }

    static int _mainThreadId = -1;

    static bool IsUnityMainThread()
    {
        if (_mainThreadId < 0)
            _mainThreadId = Thread.CurrentThread.ManagedThreadId;
        return Thread.CurrentThread.ManagedThreadId == _mainThreadId;
    }
}