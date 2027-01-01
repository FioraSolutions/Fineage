using System;
using System.Threading;
using Fineage.Net.Contract;
using UnityEngine;

/// <summary>
/// Runtime owner of <see cref="ConnectionHealthMonitor"/>: stamps inbound Zone frames on the read thread,
/// drives Ping/Pong, evaluates stall on the main thread, and exposes the action gate (#2897) and banner (#2898).
/// </summary>
public static class ConnectionHealth
{
    public const string StalledText = "Connection unstable / waiting for server...";
    public const string DisconnectedText = "Disconnected from server";

    static readonly ConnectionHealthMonitor Monitor = new ConnectionHealthMonitor();
    static Thread _heartbeat;
    static bool _disconnectBannerLatched;
    static string _latchedDisconnectMessage;
    static string _bannerText = "";
    static int _zoneLobbyActive;

    public static ConnectionHealthState State => Monitor.State;

    /// <summary>Player actions (movement, attacks, skills, pickups) must be dropped while true.</summary>
    public static bool BlocksActions => Monitor.BlocksActions;

    /// <summary>Banner text to show, or empty when hidden. "Disconnected from server" stays latched across the return to Login.</summary>
    public static string BannerText => Volatile.Read(ref _bannerText);

    public static event Action BannerChanged;

    /// <summary>The 15 s no-Pong timeout fired for the current session.</summary>
    public static bool TimedOut => Monitor.TimedOut;

    public static ConnectionHealthMonitor MonitorForTests => Monitor;
    public static bool DisconnectBannerLatchedForTests => _disconnectBannerLatched;

    // ---- network thread ----

    public static void OnZoneFrameReceived(PacketEnvelope envelope)
    {
        if (envelope == null)
            return;
        Monitor.RecordInbound();
        try
        {
            if (envelope.Opcode == NetOpcode.HelloAck)
            {
                HelloAckMsg ack = NetCodec.DecodeHelloAck(NetRxPayloadAccess.GetPayloadSpan(envelope));
                Monitor.OnHelloAck(ack.FeatureFlags, ProtocolCapabilities.FeaturePing);
            }
            else if (envelope.Opcode == NetOpcode.Pong)
            {
                PongMsg pong = NetCodec.DecodePong(NetRxPayloadAccess.GetPayloadSpan(envelope));
                Monitor.OnPong(pong.Nonce);
            }
        }
        catch (Exception ex)
        {
            Debug.LogError("[ConnHealth] failed to decode opcode 0x" + envelope.Opcode.ToString("X4") + ": " + ex.Message);
        }
    }

    // ---- session lifecycle (main thread) ----

    public static void OnZoneSessionStarted()
    {
        Monitor.ResetSession();
        EnsureHeartbeat();
    }

    public static void SetZoneLobbyActive(bool active) =>
        Volatile.Write(ref _zoneLobbyActive, active ? 1 : 0);

    public static bool ZoneLobbyActiveForTests => Volatile.Read(ref _zoneLobbyActive) != 0;

    public static void OnZoneSocketClosed(bool suppressBanner = false, bool zoneLobbyWasActive = false)
    {
        bool wasTracked = !suppressBanner
            && (Monitor.InWorld
                || zoneLobbyWasActive
                || Volatile.Read(ref _zoneLobbyActive) != 0
                || Monitor.State != ConnectionHealthState.Connected);
        Monitor.OnSocketClosed();
        if (wasTracked)
            LatchDisconnectBanner();
        Volatile.Write(ref _zoneLobbyActive, 0);
        RefreshBanner();
    }

    /// <summary>The player started a new login attempt: the previous disconnect banner goes away.</summary>
    public static void OnLoginAttempt()
    {
        // HandleZoneClosed leaves the monitor Disconnected; a new login starts from a clean link state.
        Monitor.ResetSession();
        _disconnectBannerLatched = false;
        Volatile.Write(ref _latchedDisconnectMessage, null);
        RefreshBanner();
    }

    public static void OnLocalTeardown()
    {
        Monitor.OnLocalTeardown();
        RefreshBanner();
    }

    /// <summary>The player is back in the world on a live link: the latched disconnect banner may go.</summary>
    public static void ClearDisconnectBannerLatch()
    {
        _disconnectBannerLatched = false;
        Volatile.Write(ref _latchedDisconnectMessage, null);
        RefreshBanner();
    }

    /// <summary>Latches the disconnect banner. Optional <paramref name="playerMessage"/> overrides the generic text.</summary>
    public static void LatchDisconnectBanner(string playerMessage = null)
    {
        _disconnectBannerLatched = true;
        if (!string.IsNullOrWhiteSpace(playerMessage))
            Volatile.Write(ref _latchedDisconnectMessage, playerMessage.Trim());
        RefreshBanner();
    }

    static void LatchDisconnectBanner()
    {
        LatchDisconnectBanner(null);
    }

    // ---- main thread tick ----

    public static void Tick(NetTransport zone, bool inWorld, bool loading, Func<uint, long, System.Threading.Tasks.Task> sendPing)
    {
        EnsureHeartbeat();
        Monitor.SetInWorld(inWorld && zone != null);
        Monitor.SetLoading(loading);

        if (zone != null && Monitor.TryBeginPing(out uint nonce, out long ts) && sendPing != null)
        {
            try
            {
                _ = sendPing(nonce, ts);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ConnHealth] Ping send failed: " + ex.Message);
            }
        }

        ConnectionHealthState? previous = Monitor.Evaluate(out ConnectionHealthState current);
        if (previous.HasValue)
        {
            Debug.Log("[ConnHealth] " + previous.Value + " -> " + current);
            if (current == ConnectionHealthState.Disconnected && previous.Value != ConnectionHealthState.Disconnected)
                LatchDisconnectBanner();
            // Entering a stall, or recovering from one: drop the old local move order so it does not resume.
            if (current != ConnectionHealthState.Connected || previous.Value != ConnectionHealthState.Connected)
                HaltLocalOrders();
        }

        // Back in the world on a live link: the latched "Disconnected from server" may go.
        if (Monitor.InWorld && current == ConnectionHealthState.Connected)
            _disconnectBannerLatched = false;

        RefreshBanner();
    }

    static void HaltLocalOrders()
    {
        try
        {
            LocalCastStop.HaltQueuedLocomotion();
            TargetManager targets = ControllerPacketServices.Targets;
            if (targets != null)
                targets.ClearAttackTarget();
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[ConnHealth] could not halt local orders: " + ex.Message);
        }
    }

    static void RefreshBanner()
    {
        string text;
        if (_disconnectBannerLatched || Monitor.State == ConnectionHealthState.Disconnected)
        {
            string custom = Volatile.Read(ref _latchedDisconnectMessage);
            text = string.IsNullOrEmpty(custom) ? DisconnectedText : custom;
        }
        else if (Monitor.State == ConnectionHealthState.Stalled)
            text = StalledText;
        else
            text = "";

        if (text == Volatile.Read(ref _bannerText))
            return;
        Volatile.Write(ref _bannerText, text);
        BannerChanged?.Invoke();
    }

    static void EnsureHeartbeat()
    {
        if (_heartbeat != null)
            return;
        _heartbeat = new Thread(() =>
        {
            while (true)
            {
                Monitor.Heartbeat();
                Thread.Sleep(500);
            }
        })
        {
            IsBackground = true,
            Name = "FineageConnectionHealthHeartbeat"
        };
        _heartbeat.Start();
    }

    public static void ResetForTests()
    {
        Monitor.ResetSession();
        _disconnectBannerLatched = false;
        Volatile.Write(ref _latchedDisconnectMessage, null);
        Volatile.Write(ref _bannerText, "");
        Volatile.Write(ref _zoneLobbyActive, 0);
    }
}
