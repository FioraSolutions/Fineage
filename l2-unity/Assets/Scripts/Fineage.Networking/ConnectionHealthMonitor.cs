using System;
using System.Diagnostics;
using System.Threading;

public enum ConnectionHealthState
{
    Connected = 0,
    Stalled = 1,
    Disconnected = 2,
}

/// <summary>
/// Zone link health (#2898 / #2897). Inbound Zone packets are stamped on the network read thread with a
/// monotonic clock; the main thread only evaluates. Silence is counted from
/// max(lastInbound, unansweredPingSentAt), so a Ping that is still waiting for its Pong is the reference
/// point, and any later inbound packet proves the link is alive.
/// A whole-process pause (OS sleep / resume, a frozen process during a loading screen) is detected by a
/// background heartbeat that stops together with every other thread; a main-thread-only freeze leaves the
/// heartbeat and the read thread running, so it never resets the timers and never fakes a stall.
/// </summary>
public sealed class ConnectionHealthMonitor
{
    public const double PingIntervalSeconds = 2.0;
    public const double StalledAfterSeconds = 4.0;
    public const double DisconnectedAfterSeconds = 15.0;
    /// <summary>Heartbeat gap above this means the whole process was paused (sleep), not just the main thread.</summary>
    public const double ProcessPauseGapSeconds = 3.0;

    readonly Func<long> _now;
    readonly long _frequency;
    readonly object _gate = new object();

    long _lastInbound;
    bool _hasUnansweredPing;
    uint _unansweredNonce;
    long _unansweredPingSentAt;
    long _lastPingAnsweredAt;
    bool _hasAnsweredPing;
    uint _nextNonce = 1;

    bool _featurePingGranted;
    bool _helloAcked;
    bool _inWorld;
    bool _socketClosed;
    bool _loading;

    long _lastHeartbeat;
    bool _heartbeatStarted;
    long _resetFloor;
    bool _timedOut;

    ConnectionHealthState _state = ConnectionHealthState.Connected;

    public ConnectionHealthMonitor() : this(() => Stopwatch.GetTimestamp(), Stopwatch.Frequency) { }

    public ConnectionHealthMonitor(Func<long> now, long frequency)
    {
        _now = now ?? throw new ArgumentNullException(nameof(now));
        _frequency = frequency > 0 ? frequency : Stopwatch.Frequency;
        long t = _now();
        _lastInbound = t;
        _resetFloor = t;
        _lastHeartbeat = t;
    }

    public ConnectionHealthState State { get { lock (_gate) return _state; } }

    /// <summary>True while player actions must be dropped (stalled or disconnected link).</summary>
    public bool BlocksActions
    {
        get { lock (_gate) return _state != ConnectionHealthState.Connected; }
    }

    public bool FeaturePingGranted { get { lock (_gate) return _featurePingGranted; } }
    public bool HasUnansweredPing { get { lock (_gate) return _hasUnansweredPing; } }
    public bool InWorld { get { lock (_gate) return _inWorld; } }

    /// <summary>The 15 s no-Pong timeout fired for this session; Disconnected is final until the next session.</summary>
    public bool TimedOut { get { lock (_gate) return _timedOut; } }

    double Seconds(long ticks) => ticks / (double)_frequency;

    /// <summary>New zone socket: forget the previous link.</summary>
    public void ResetSession()
    {
        lock (_gate)
        {
            long t = _now();
            _lastInbound = t;
            _resetFloor = t;
            _lastHeartbeat = t;
            _hasUnansweredPing = false;
            _hasAnsweredPing = false;
            _featurePingGranted = false;
            _helloAcked = false;
            _inWorld = false;
            _socketClosed = false;
            _loading = false;
            _timedOut = false;
            _state = ConnectionHealthState.Connected;
        }
    }

    /// <summary>Network thread: any inbound Zone frame.</summary>
    public void RecordInbound()
    {
        long t = _now();
        lock (_gate)
            _lastInbound = t;
    }

    /// <summary>Network thread: Zone HelloAck with the granted feature flags.</summary>
    public void OnHelloAck(uint grantedFeatureFlags, uint featurePingBit)
    {
        lock (_gate)
        {
            _helloAcked = true;
            _featurePingGranted = (grantedFeatureFlags & featurePingBit) != 0;
        }
    }

    /// <summary>Network thread: Pong echo.</summary>
    public void OnPong(uint nonce)
    {
        lock (_gate)
        {
            if (_hasUnansweredPing && nonce == _unansweredNonce)
            {
                _hasUnansweredPing = false;
                _hasAnsweredPing = true;
                _lastPingAnsweredAt = _now();
            }
        }
    }

    public void SetInWorld(bool inWorld)
    {
        lock (_gate)
        {
            if (inWorld && !_inWorld)
            {
                long t = _now();
                _resetFloor = Math.Max(_resetFloor, t);
            }
            _inWorld = inWorld;
        }
    }

    /// <summary>Zone socket closed unexpectedly while the character was in the world.</summary>
    public void OnSocketClosed()
    {
        lock (_gate)
        {
            if (_inWorld || _state != ConnectionHealthState.Connected)
                _socketClosed = true;
            _inWorld = false;
            _hasUnansweredPing = false;
            if (_socketClosed)
                _state = ConnectionHealthState.Disconnected;
        }
    }

    /// <summary>Local teardown (restart / logout / quit): no disconnect banner.</summary>
    public void OnLocalTeardown()
    {
        ResetSession();
    }

    /// <summary>Loading screen active: timers are held and restarted when it ends.</summary>
    public void SetLoading(bool loading)
    {
        lock (_gate)
        {
            long t = _now();
            if (loading || _loading)
                _resetFloor = Math.Max(_resetFloor, t);
            if (_loading && !loading)
                _state = _socketClosed ? ConnectionHealthState.Disconnected : ConnectionHealthState.Connected;
            _loading = loading;
        }
    }

    /// <summary>Background heartbeat thread.</summary>
    public void Heartbeat()
    {
        long t = _now();
        lock (_gate)
        {
            DetectProcessPauseLocked(t);
            _heartbeatStarted = true;
            _lastHeartbeat = t;
        }
    }

    /// <summary>
    /// Whole process paused (OS sleep): the heartbeat thread stopped together with everything else.
    /// Restart the silence window from resume. Caller holds <see cref="_gate"/>.
    /// </summary>
    void DetectProcessPauseLocked(long t)
    {
        if (!_heartbeatStarted || Seconds(t - _lastHeartbeat) <= ProcessPauseGapSeconds)
            return;
        _resetFloor = Math.Max(_resetFloor, t);
        _hasUnansweredPing = false;
        if (!_socketClosed && !_timedOut)
            _state = ConnectionHealthState.Connected;
        // Treat the resume as a fresh heartbeat so the gap is consumed once.
        _lastHeartbeat = t;
    }

    /// <summary>
    /// Main thread. Returns true and the Ping nonce when a Ping must be sent now.
    /// Only after HelloAck granted FeaturePing, only in world, at most one unanswered Ping.
    /// </summary>
    public bool TryBeginPing(out uint nonce, out long clientTimestamp)
    {
        nonce = 0;
        clientTimestamp = 0;
        lock (_gate)
        {
            if (!_helloAcked || !_featurePingGranted || !_inWorld || _socketClosed || _loading || _timedOut)
                return false;
            if (_hasUnansweredPing)
                return false;
            long t = _now();
            if (_hasAnsweredPing && Seconds(t - _lastPingAnsweredAt) < PingIntervalSeconds)
                return false;
            nonce = _nextNonce++;
            clientTimestamp = t;
            _hasUnansweredPing = true;
            _unansweredNonce = nonce;
            _unansweredPingSentAt = t;
            return true;
        }
    }

    /// <summary>Main thread evaluation. Returns the previous state when it changed, otherwise null.</summary>
    public ConnectionHealthState? Evaluate(out ConnectionHealthState current)
    {
        lock (_gate)
        {
            ConnectionHealthState before = _state;
            long nowTicks = _now();
            // Waking from OS sleep before the heartbeat thread ran must not disconnect the session.
            DetectProcessPauseLocked(nowTicks);
            if (_socketClosed || _timedOut)
            {
                _state = ConnectionHealthState.Disconnected;
            }
            else if (!_inWorld || _loading)
            {
                if (!_inWorld)
                    _state = ConnectionHealthState.Connected;
            }
            else if (!_featurePingGranted || !_hasUnansweredPing)
            {
                // Silence is only meaningful while a Ping waits for its Pong.
                _state = ConnectionHealthState.Connected;
            }
            else
            {
                long reference = Math.Max(_lastInbound, _resetFloor);
                if (_hasUnansweredPing)
                    reference = Math.Max(reference, _unansweredPingSentAt);
                double silent = Seconds(nowTicks - reference);
                if (silent >= DisconnectedAfterSeconds)
                {
                    _state = ConnectionHealthState.Disconnected;
                    _timedOut = true;
                }
                else if (silent >= StalledAfterSeconds)
                    _state = ConnectionHealthState.Stalled;
                else
                    _state = ConnectionHealthState.Connected;
            }

            current = _state;
            return before != _state ? before : (ConnectionHealthState?)null;
        }
    }
}
