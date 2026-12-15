using System;
using UnityEngine;

/// <summary>
/// Thin transport abstraction for Zone communication (#131).
/// The local player profile is the transport-owned
/// <see cref="PlayerInfo"/> seam: asmdef code (PlayMode tests) seeds it the
/// same way the net session fills it before <c>LoadSWMap</c>, without reaching
/// for the ACS concrete transport.
/// </summary>
public interface IZoneTransport
{
    /// <summary>
    /// Local player profile the world scene reads to spawn the player
    /// (<c>ZoneCommands.LocalPlayerInfo</c> delegates here). Implementations
    /// keep a live instance: callers mutate the struct fields through it.
    /// </summary>
    PlayerInfoInterlude PlayerInfo { get; set; }
    /// <summary>
    /// Handle an outgoing game command on the zone path.
    /// Returns true when the command was consumed (including intentional no-ops).
    /// </summary>
    bool TrySendGameCommand(INetworkCommand command);

    /// <summary>
    /// True when the zone TCP socket is open. Not the same as <see cref="HasSession"/> —
    /// a NetSession GameObject can exist while the wire is already down.
    /// </summary>
    bool Connected { get; }

    /// <summary>True when a NetSession host object is bound (may be disconnected).</summary>
    bool HasSession { get; }

    /// <summary>Coarse zone lifecycle (Disconnected → Connecting → … → InWorld).</summary>
    ZoneConnectionState ConnectionState { get; }

    int SessionObjectId { get; }

    /// <summary>Begin a new session (connect + Hello + Auth + EnterWorld).</summary>
    void BeginSession(string account, string password);

    /// <summary>Send a movement intent to the zone server.</summary>
    void SendMove(Vector3 fromUnity, Vector3 toUnity);

    /// <summary>Graceful disconnect.</summary>
    void Disconnect();

    /// <summary>
    /// Destroy the bound session host. Does not fall back to a singleton and does not raise <see cref="OnDisconnected"/>.
    /// No-op when nothing was bound.
    /// </summary>
    void ReleaseSessionHost();

    /// <summary>
    /// Raise <see cref="OnDisconnected"/> once (remote close or intentional disconnect).
    /// Idempotent until the next successful zone connect.
    /// </summary>
    void NotifyDisconnected();

    /// <summary>
    /// Fired on the main thread when the connection drops unexpectedly or via <see cref="Disconnect"/>.
    /// </summary>
    event Action OnDisconnected;
}
