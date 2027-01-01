using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Fineage.Net.Contract;
using UnityEngine;

/// <summary>
/// Ephemeral zone TCP probes for Server Select ping column (#3037). Never registers with NetSession or ConnectionHealth.
/// </summary>
public sealed class ZoneHealthProbeService : IDisposable
{
    public delegate void PingSampleHandler(int serverId, int? pingMs);

    const int MaxParallelProbes = 3;
    const int ProbeTimeoutMs = 4000;
    const int IntervalHealthyMs = 5000;
    const int IntervalBackoff1Ms = 10000;
    const int IntervalBackoff2Ms = 20000;

    readonly Action<Action> _postMain;
    readonly PingSampleHandler _onSample;
    readonly SemaphoreSlim _parallel = new SemaphoreSlim(MaxParallelProbes, MaxParallelProbes);

    CancellationTokenSource _cts;
    Task _scheduler;
    int _flowSessionId;
    IReadOnlyList<GameServerEntryNet> _servers = Array.Empty<GameServerEntryNet>();
    readonly ConcurrentDictionary<int, ProbeSchedule> _schedules = new ConcurrentDictionary<int, ProbeSchedule>();
    readonly ConcurrentDictionary<int, byte> _timeoutWarned = new ConcurrentDictionary<int, byte>();

    sealed class ProbeSchedule
    {
        public int NextDueUnixMs;
        public int BackoffTier;
        public int InFlight;
    }

    public ZoneHealthProbeService(Action<Action> postMain, PingSampleHandler onSample)
    {
        _postMain = postMain ?? throw new ArgumentNullException(nameof(postMain));
        _onSample = onSample;
    }

    public void Start(int flowSessionId, IReadOnlyList<GameServerEntryNet> servers)
    {
        StopSchedulerOnly();
        _flowSessionId = flowSessionId;
        _servers = servers ?? Array.Empty<GameServerEntryNet>();
        _schedules.Clear();
        _timeoutWarned.Clear();
        _cts = new CancellationTokenSource();
        _scheduler = Task.Run(() => SchedulerLoopAsync(_cts.Token));
    }

    public void Dispose()
    {
        StopSchedulerOnly();
        _schedules.Clear();
        _timeoutWarned.Clear();
        _servers = Array.Empty<GameServerEntryNet>();
    }

    void StopSchedulerOnly()
    {
        try { _cts?.Cancel(); } catch { /* ignore */ }
        _cts = null;
        _scheduler = null;
    }

    async Task SchedulerLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            int now = Environment.TickCount;
            foreach (GameServerEntryNet entry in _servers)
            {
                if (ct.IsCancellationRequested)
                    return;
                if (!ServerSelectPresentation.IsPingableStatus(entry.Status))
                    continue;

                ProbeSchedule schedule = _schedules.GetOrAdd(entry.ServerId, _ => new ProbeSchedule { NextDueUnixMs = now });
                if (schedule.InFlight != 0 || now < schedule.NextDueUnixMs)
                    continue;

                await _parallel.WaitAsync(ct).ConfigureAwait(false);
                if (ct.IsCancellationRequested)
                {
                    _parallel.Release();
                    return;
                }

                schedule.InFlight = 1;
                int session = _flowSessionId;
                _ = RunProbeAsync(entry, schedule, session, ct).ContinueWith(
                    _ => _parallel.Release(),
                    TaskScheduler.Default);
            }

            await Task.Delay(250, ct).ConfigureAwait(false);
        }
    }

    async Task RunProbeAsync(GameServerEntryNet entry, ProbeSchedule schedule, int flowSessionId, CancellationToken ct)
    {
        int? pingMs = null;
        bool hardFault = false;
        try
        {
            pingMs = await MeasurePingAsync(entry, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            schedule.InFlight = 0;
            return;
        }
        catch (Exception ex)
        {
            hardFault = true;
            Debug.LogError("[ZoneHealthProbe] probe fault serverId=" + entry.ServerId + ": " + ex.Message);
        }
        finally
        {
            schedule.InFlight = 0;
        }

        if (ct.IsCancellationRequested || flowSessionId != _flowSessionId)
            return;

        if (pingMs == null && !hardFault)
        {
            if (_timeoutWarned.TryAdd(entry.ServerId, 1) == true)
                Debug.LogWarning("[ZoneHealthProbe] probe timed out or unreachable for serverId=" + entry.ServerId);
            schedule.BackoffTier = Math.Min(schedule.BackoffTier + 1, 2);
        }
        else if (pingMs != null)
        {
            _timeoutWarned.TryRemove(entry.ServerId, out _);
            schedule.BackoffTier = 0;
        }

        int delay = schedule.BackoffTier switch
        {
            0 => IntervalHealthyMs,
            1 => IntervalBackoff1Ms,
            _ => IntervalBackoff2Ms
        };
        schedule.NextDueUnixMs = Environment.TickCount + delay;

        int capturedSession = flowSessionId;
        int capturedServerId = entry.ServerId;
        int? sample = pingMs;
        _postMain(() =>
        {
            if (capturedSession != _flowSessionId)
                return;
            _onSample?.Invoke(capturedServerId, sample);
        });
    }

    async Task<int?> MeasurePingAsync(GameServerEntryNet entry, CancellationToken ct)
    {
        int port = entry.Port;
        if (port < 1 || port > 65535)
        {
            Debug.LogError("[ZoneHealthProbe] invalid port for serverId=" + entry.ServerId + " port=" + port);
            return null;
        }

        if (!FineageWireConfig.ZoneHostAllowlist.TryValidate(entry.Host, out string normalized))
        {
            Debug.LogError("[ZoneHealthProbe] host not allowlisted for serverId=" + entry.ServerId);
            return null;
        }

        using var probeCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        probeCts.CancelAfter(ProbeTimeoutMs);

        NetTransport transport = null;
        var state = new ProbeWireState();
        var resultTcs = new TaskCompletionSource<int?>(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            transport = new NetTransport(
                envelope => HandleProbePacket(envelope, transport, state, resultTcs),
                _ => resultTcs.TrySetResult(null));

            await transport.ConnectAsync(normalized, port, probeCts.Token).ConfigureAwait(false);
            await transport.SendAsync(
                NetOpcode.Hello,
                NetCodec.EncodeHello(new HelloMsg
                {
                    ClientName = "unity-zone-health-probe",
                    FeatureFlags = ProtocolCapabilities.FeatureSession
                        | ProtocolCapabilities.FeatureWorldPresence
                        | ProtocolCapabilities.FeaturePing
                        | ProtocolCapabilities.FeatureZoneHealthProbe
                }),
                0,
                probeCts.Token).ConfigureAwait(false);

            using (probeCts.Token.Register(() => resultTcs.TrySetResult(null)))
                return await resultTcs.Task.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception ex)
        {
            Debug.LogWarning(
                "[ZoneHealthProbe] probe failed for serverId=" + entry.ServerId + " host=" + normalized + ":" + port + ": "
                + ex.Message);
            return null;
        }
        finally
        {
            if (resultTcs != null && !resultTcs.Task.IsCompleted)
                resultTcs.TrySetResult(null);
            transport?.Dispose();
        }
    }

    sealed class ProbeWireState
    {
        public long PingSentTicks;
        public bool HelloAckSeen;
    }

    static void HandleProbePacket(
        PacketEnvelope envelope,
        NetTransport transport,
        ProbeWireState state,
        TaskCompletionSource<int?> resultTcs)
    {
        try
        {
        if (resultTcs.Task.IsCompleted)
            return;

        if (envelope.Opcode == NetOpcode.HelloAck)
        {
            HelloAckMsg ack = NetCodec.DecodeHelloAck(NetRxPayloadAccess.GetPayloadSpan(envelope));
            if ((ack.FeatureFlags & ProtocolCapabilities.FeatureZoneHealthProbe) == 0)
            {
                Debug.LogError("[ZoneHealthProbe] server did not grant FeatureZoneHealthProbe");
                resultTcs.TrySetResult(null);
                return;
            }

            state.HelloAckSeen = true;
            state.PingSentTicks = System.Diagnostics.Stopwatch.GetTimestamp();
            uint nonce = (uint)Environment.TickCount;
            long clientTimestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            try
            {
                transport.SendAsync(
                    NetOpcode.Ping,
                    NetCodec.EncodePing(new PingMsg { Nonce = nonce, ClientTimestamp = clientTimestamp }),
                    0).GetAwaiter().GetResult();
            }
            catch
            {
                resultTcs.TrySetResult(null);
            }

            return;
        }

        if (envelope.Opcode == NetOpcode.Pong && state.HelloAckSeen)
        {
            NetCodec.DecodePong(NetRxPayloadAccess.GetPayloadSpan(envelope));
            long elapsedTicks = System.Diagnostics.Stopwatch.GetTimestamp() - state.PingSentTicks;
            double ms = elapsedTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            int rounded = RoundProbePingMs(ms);
            resultTcs.TrySetResult(rounded < 0 ? (int?)null : rounded);
        }
        }
        finally
        {
            NetRxPayloadAccess.ReleasePayload(envelope);
        }
    }

    /// <summary>Decode the probe Hello body for EditMode wire guards (no credentials on this socket).</summary>
    public static HelloMsg DecodeProbeHelloForWireGuard(byte[] payload) => NetCodec.DecodeHello(payload);

    internal static int RoundProbePingMs(double ms)
    {
        if (ms < 0)
            return -1;
        int rounded = (int)Math.Round(ms);
        if (rounded == 0 && ms > 0)
            return 1;
        return rounded;
    }
}