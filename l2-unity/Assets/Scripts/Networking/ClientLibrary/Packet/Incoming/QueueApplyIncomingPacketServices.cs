using System;
using System.Collections.Generic;

/// <summary>
/// Queue and world/domain/message apply dispatch for incoming handlers (#142 batch slice 158).
/// </summary>
public static class QueueApplyIncomingPacketServices
{
    private static PacketApplyQueue _applyQueue;
    private static EventProcessor _events;

    public static void Bind(PacketApplyQueue applyQueue = null, EventProcessor events = null)
    {
        if (applyQueue != null)
            _applyQueue = applyQueue;
        if (events != null)
            _events = events;
    }

    /// <summary>App <see cref="PacketApplyQueue"/> is not cleared on game-scope teardown (#2825).</summary>
    public static void UnbindGameScope() { }

    public static void ApplyWorld(Action<WorldPacketApply> apply)
    {
        WorldPacketApply worldApply = LocatorApplyIncomingPacketServices.WorldApply;
        if (worldApply != null && apply != null)
            apply(worldApply);
    }

    public static void QueueWorld(Action<WorldPacketApply> apply)
    {
        if (apply == null)
            return;
        Queue(() => ApplyWorld(apply));
    }

    public static void ApplyDomain(Action<IWorldDomainSink> apply)
    {
        IWorldDomainSink domain = LocatorApplyIncomingPacketServices.Domain;
        if (domain != null && apply != null)
            apply(domain);
    }

    public static void QueueDomain(Action<IWorldDomainSink> apply)
    {
        if (apply == null)
            return;
        Queue(() => ApplyDomain(apply));
    }

    public static void ApplyMessage(Action<MessagePacketApply> apply)
    {
        MessagePacketApply messageApply = LocatorApplyIncomingPacketServices.MessageApply;
        if (messageApply != null && apply != null)
            apply(messageApply);
    }

    /// <summary>Game-scoped deferred apply (invalidated on <see cref="GameLifetimeScope"/> teardown).</summary>
    public static void Queue(Action action) => Enqueue(action, gameScoped: true);

    /// <summary>Lobby/login deferred apply (not gated by game-scope generation).</summary>
    public static void QueueLobby(Action action) => Enqueue(action, gameScoped: false);

    static void Enqueue(Action action, bool gameScoped)
    {
        if (action == null)
            return;

        if (gameScoped)
            action = GameScopeApplyGeneration.WrapGameScopedApply(action);

        if (_applyQueue != null)
        {
            _applyQueue.Queue(action);
            return;
        }

        EventProcessor processor = _events != null ? _events : NetworkingPacketServices.Events;
        if (processor != null)
            processor.QueueEvent(action);
        else
            NetworkingPacketServices.Queue(action);
    }
}
