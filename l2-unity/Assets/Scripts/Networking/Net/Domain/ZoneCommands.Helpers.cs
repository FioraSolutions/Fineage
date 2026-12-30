using System;
using VContainer;

public static partial class ZoneCommands
{
    public static void Clear()
    {
        _transport = null;
    }

    public static bool Send(INetworkCommand command)
    {
        if (command == null)
            return false;
        IZoneTransport transport = Transport;
        if (transport == null)
        {
            FineageLog.Warn(FineageLogCategory.GameNet, "TX dropped (no transport): " + command.GetType().Name);
            return false;
        }
        // Block gameplay TX when the zone socket is down (GPT reconnect P0 slice).
        // BeginSession / lobby still go through IZoneTransport.BeginSession, not Send.
        if (!transport.Connected)
        {
            FineageLog.Warn(
                FineageLogCategory.GameNet,
                "TX dropped (not connected, state=" + transport.ConnectionState + "): "
                + command.GetType().Name);
            return false;
        }
        // Stalled / disconnected link (#2897): drop player actions instead of queueing them,
        // so nothing burst-fires when the link recovers.
        if (ConnectionHealth.BlocksActions && ConnectionHealthActionGate.IsPlayerAction(command))
        {
            FineageLog.Warn(
                FineageLogCategory.GameNet,
                "TX dropped (connection " + ConnectionHealth.State + "): " + command.GetType().Name);
            return false;
        }
        return transport.TrySendGameCommand(command);
    }

    /// <summary>
    /// Delegates to <see cref="IZoneTransport.PlayerInfo"/> on the bound transport —
    /// the one record the net session writes on EntitySpawn and the world reads
    /// to spawn the player. Without a bound transport reads yield a default
    /// (identity-less) record and writes are dropped.
    /// </summary>
    public static PlayerInfoInterlude LocalPlayerInfo
    {
        get { return Transport != null ? Transport.PlayerInfo : default; }
        set
        {
            if (Transport != null)
                Transport.PlayerInfo = value;
        }
    }
}
