using System;
using UnityEngine;

public partial class WorldClock
{
    const float DefaultMobiusClockSpeed = 6f;
    /// <summary>Held world hour until the first valid zone <c>ClientSetTime</c> (no server sync yet).</summary>
    const float DefaultPreSyncWorldHour = 12f;

    bool _mobiusServerClock;
    bool _loggedAwaitingServerTime;
    bool _loggedClientSetTimeRejectionForSession;
    int _mobiusGameMinutesAnchor;
    float _mobiusSyncUnscaledTime;
    float _mobiusRealSecondsPerGameMinute = 10f;

    public event Action<int, int> GameTimeLabelChanged;

    public bool HasMobiusServerClock => _mobiusServerClock;

    public bool TryGetMobiusGameHourMinute(out int hour24, out int minute)
    {
        hour24 = 0;
        minute = 0;
        if (!_mobiusServerClock)
            return false;

        float total = CurrentMobiusGameMinutes();
        int totalMinutes = Mathf.FloorToInt(total) % InterludeMinimapGameTime.MinutesPerGameDay;
        if (totalMinutes < 0)
            totalMinutes += InterludeMinimapGameTime.MinutesPerGameDay;
        hour24 = totalMinutes / 60;
        minute = totalMinutes % 60;
        return true;
    }

    public void ApplyMobiusClientSetTime(int gameMinutes, int clockSpeed)
    {
        if (!TryValidateMobiusClientSetTime(gameMinutes, clockSpeed, out string rejectDetail))
        {
            LogClientSetTimeRejectionOnce(gameMinutes, clockSpeed, rejectDetail);
            if (!_mobiusServerClock)
                EnsurePreSyncDefaultWorldHour();
            return;
        }

        if (clockSpeed != (int)DefaultMobiusClockSpeed)
        {
            Debug.LogError(
                "[GameTime] ClientSetTime clock speed " + clockSpeed +
                " differs from Mobius Interlude default " + (int)DefaultMobiusClockSpeed +
                "; using server value for advance rate.");
        }

        _mobiusServerClock = true;
        _holdAtHour = false;
        _loggedAwaitingServerTime = false;
        WorldClockGameTimeAwait.Reset();
        _mobiusGameMinutesAnchor = gameMinutes;
        _mobiusSyncUnscaledTime = Time.unscaledTime;
        _mobiusRealSecondsPerGameMinute = 60f / clockSpeed;
        _dayDurationMinutes = InterludeMinimapGameTime.MinutesPerGameDay * _mobiusRealSecondsPerGameMinute / 60f;
        _startClock = true;
        PushMobiusGameTimeFromMinutes(CurrentMobiusGameMinutes());
    }

    float CurrentMobiusGameMinutes()
    {
        float elapsed = Time.unscaledTime - _mobiusSyncUnscaledTime;
        float advanced = elapsed / _mobiusRealSecondsPerGameMinute;
        float total = _mobiusGameMinutesAnchor + advanced;
        total %= InterludeMinimapGameTime.MinutesPerGameDay;
        if (total < 0f)
            total += InterludeMinimapGameTime.MinutesPerGameDay;
        return total;
    }

    void TickMobiusServerClock()
    {
        if (!_mobiusServerClock)
            return;

        PushMobiusGameTimeFromMinutes(CurrentMobiusGameMinutes());
    }

    void PushMobiusGameTimeFromMinutes(float totalMinutes)
    {
        SetWorldHours(totalMinutes / 60f);
        int hour = Mathf.FloorToInt(totalMinutes / 60f) % 24;
        int minute = Mathf.FloorToInt(totalMinutes) % 60;
        GameTimeLabelChanged?.Invoke(hour, minute);
    }

    void LogAwaitingServerGameTimeOnce()
    {
        if (!WorldClockGameTimeAwait.ShouldLogMissingClientSetTime(
                Application.isPlaying,
                _mobiusServerClock,
                _loggedAwaitingServerTime,
                AppFlow.CurrentPhase,
                Time.unscaledTime))
        {
            return;
        }

        _loggedAwaitingServerTime = true;
        Debug.LogError(
            "[GameTime] No ClientSetTime from zone yet; minimap clock and day/night stay frozen until server sync.");
    }

    public static void ResetGameTimeSyncDiagnostics()
    {
        WorldClockGameTimeAwait.Reset();
        if (_instance != null)
        {
            _instance._loggedAwaitingServerTime = false;
            _instance._loggedClientSetTimeRejectionForSession = false;
        }
    }

    /// <summary>
    /// Clears Mobius sync from the prior login/world session. Call only on relogin or disconnect,
    /// not during in-flight world load (early <c>ClientSetTime</c> must survive until session end).
    /// </summary>
    public static void ResetServerClockForNewSession()
    {
        if (_instance != null)
            _instance.ClearMobiusServerSyncState();

        WorldClock bound = WorldClockPacketServices.Clock;
        if (bound != null && bound != _instance)
            bound.ClearMobiusServerSyncState();
    }

    void ClearMobiusServerSyncState()
    {
        _mobiusServerClock = false;
        _loggedAwaitingServerTime = false;
        _loggedClientSetTimeRejectionForSession = false;
        _mobiusGameMinutesAnchor = 0;
        _mobiusSyncUnscaledTime = 0f;
        _mobiusRealSecondsPerGameMinute = 10f;
        _holdAtHour = true;
        _heldHour = DefaultPreSyncWorldHour;
        _startClock = false;
    }

    static bool TryValidateMobiusClientSetTime(int gameMinutes, int clockSpeed, out string rejectDetail)
    {
        rejectDetail = null;
        if (gameMinutes < 0 || gameMinutes >= InterludeMinimapGameTime.MinutesPerGameDay)
        {
            rejectDetail = "gameMinutes must be in [0, " + (InterludeMinimapGameTime.MinutesPerGameDay - 1) + "]";
            return false;
        }

        float speed = clockSpeed;
        if (float.IsNaN(speed) || float.IsInfinity(speed) || clockSpeed <= 0)
        {
            rejectDetail = "clockSpeed must be a finite positive integer";
            return false;
        }

        return true;
    }

    void LogClientSetTimeRejectionOnce(int gameMinutes, int clockSpeed, string rejectDetail)
    {
        if (_loggedClientSetTimeRejectionForSession)
            return;

        _loggedClientSetTimeRejectionForSession = true;
        Debug.LogError(
            "[GameTime] ClientSetTime rejected (" + rejectDetail + "): gameMinutes=" + gameMinutes +
            " clockSpeed=" + clockSpeed + ". Packet ignored; minimap and day/night keep the current clock.");
    }

    void EnsurePreSyncDefaultWorldHour()
    {
        _holdAtHour = true;
        _heldHour = DefaultPreSyncWorldHour;
        _startClock = false;
        PinAtHour(DefaultPreSyncWorldHour);
    }

    public static void NotifyWorldEnteredForGameTimeSync()
    {
        if (_instance != null)
            _instance._loggedAwaitingServerTime = false;
        WorldClockGameTimeAwait.BeginWorldGrace(Time.unscaledTime);
    }
}