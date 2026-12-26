using System;
using UnityEngine;

/// <summary>
/// Thin transport abstraction for Zone communication (#131).
/// </summary>
public interface IZoneTransport
{
    /// <summary>
    /// The profile of the local player selected on this session — the single
    /// record the world spawn is built from. Written by the net session when
    /// the server sends the own EntitySpawn (before OnCharacterSelect triggers
    /// LoadSWMap) and patched in place by later packets (PlayerStats, UserInfo)
    /// while the profile's component objects are reused; reset to a default
    /// (identity-less) record when the zone disconnects so a stale spawn
    /// cannot leak into a later reconnect. Read by LoadSWMap for the tile and
    /// coordinates, by the world after tile load to spawn the player, by the
    /// gear/session apply paths for stats and paperdoll, and by inventory,
    /// clan and trade windows for weight and identity. The static
    /// <c>ZoneCommands.LocalPlayerInfo</c> accessor delegates here; callers
    /// must treat the returned struct as a snapshot — to change fields, write
    /// a whole record or mutate the shared components and assign it back.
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

    /// <summary>Char select on the existing zone socket after Restart (#2915).</summary>
    bool IsZoneLobbyActive { get; }

    /// <summary>Restart accepted: reset world state and keep the zone link for roster/handoff.</summary>
    void BeginZoneLobbyRestartToCharacterSelect();

    /// <summary>Menu scene finished loading after a zone-lobby restart; apply or request roster.</summary>
    void NotifyZoneLobbyFrontEndReady();

    /// <summary>Explicit Re-Login from char select while <see cref="IsZoneLobbyActive"/>.</summary>
    void CloseZoneLobbyForRelogin();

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
