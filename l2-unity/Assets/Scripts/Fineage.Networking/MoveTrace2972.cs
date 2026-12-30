using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using UnityEngine;

/// <summary>
/// #2972 movement / locomotion animation diagnostics. Active only when <c>FINEAGE_MOVE_TRACE_2972=1</c>.
/// Events are buffered in memory and written to <see cref="FileName"/> on flush (quit, disable, or hotkey).
/// Every line includes wall-clock ms and <see cref="CurrentClickId"/> for cross-log correlation.
/// </summary>
public static class MoveTrace2972
{
    public const string Variable = "FINEAGE_MOVE_TRACE_2972";
    public const string FileName = "move-trace-2972.txt";

    static bool _resolved;
    static bool _enabled;
    static string _path;
    static int _mainThreadId = -1;
    static long _monoOriginTicks;
    static int _clickId;
    static readonly List<string> Buffer = new List<string>(4096);
    static readonly object Gate = new object();
    static int _dropped;
    const int MaxBufferedLines = 200_000;

    static readonly Regex Ipv4Pattern = new Regex(
        @"\b\d{1,3}\.\d{1,3}\.\d{1,3}\.\d{1,3}\b",
        RegexOptions.Compiled);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void RegisterLifecycle()
    {
        _mainThreadId = Thread.CurrentThread.ManagedThreadId;
        _monoOriginTicks = Stopwatch.GetTimestamp();
        Application.quitting += OnQuitting;
    }

    static void OnQuitting() => Flush();

    public static bool Enabled
    {
        get
        {
            if (!_resolved)
                ResolveFromEnvironment();
            return _enabled;
        }
        set
        {
            if (_enabled && !value)
                Flush();
            _enabled = value;
            _resolved = true;
        }
    }

    public static int CurrentClickId => _clickId;

    static void ResolveFromEnvironment()
    {
        _path = L2DiagPaths.DiagFile(FileName);
        _enabled = IsTruthy(Environment.GetEnvironmentVariable(Variable)) && !string.IsNullOrEmpty(_path);
        _resolved = true;
    }

    static bool IsTruthy(string value)
    {
        if (string.IsNullOrEmpty(value))
            return false;
        string v = value.Trim().ToLowerInvariant();
        return v == "1" || v == "true" || v == "on" || v == "yes";
    }

    public static long WallUnixMs() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    static long MonoMs()
    {
        long delta = Stopwatch.GetTimestamp() - _monoOriginTicks;
        return (long)(delta * 1000.0 / Stopwatch.Frequency);
    }

    static bool OnMainThread => Thread.CurrentThread.ManagedThreadId == _mainThreadId;

    /// <summary>Starts a new ground-click / move-order correlation id.</summary>
    public static int BeginClick()
    {
        if (!Enabled)
            return _clickId;
        return ++_clickId;
    }

    public static void Record(string eventName, string fields)
    {
        if (!Enabled)
            return;

        var sb = new StringBuilder(280);
        sb.Append(DateTime.UtcNow.ToString("HH:mm:ss.fff"));
        sb.Append(" wall=").Append(WallUnixMs());
        sb.Append(" monoMs=").Append(MonoMs());
        sb.Append(" frame=").Append(OnMainThread ? Time.frameCount : -1);
        sb.Append(" clickId=").Append(_clickId);
        sb.Append(' ').Append(eventName);
        if (!string.IsNullOrEmpty(fields))
            sb.Append(' ').Append(SanitizeFields(fields));

        lock (Gate)
        {
            if (Buffer.Count >= MaxBufferedLines)
            {
                _dropped++;
                return;
            }

            Buffer.Add(sb.ToString());
        }
    }

    static string SanitizeFields(string fields)
    {
        if (string.IsNullOrEmpty(fields))
            return fields;
        if (fields.IndexOf('@') >= 0)
            return "REDACTED";
        return Ipv4Pattern.Replace(fields, "REDACTED");
    }

    public static void Flush()
    {
        if (!_resolved)
            ResolveFromEnvironment();

        string[] lines;
        int dropped;
        lock (Gate)
        {
            dropped = _dropped;
            if (Buffer.Count == 0 && dropped == 0)
                return;
            lines = Buffer.ToArray();
            Buffer.Clear();
            _dropped = 0;
        }

        if (string.IsNullOrEmpty(_path))
            return;

        try
        {
            var sb = new StringBuilder(lines.Length * 160);
            if (dropped > 0)
                sb.Append("# droppedLines=").Append(dropped).Append('\n');
            for (int i = 0; i < lines.Length; i++)
                sb.Append(lines[i]).Append('\n');
            lock (Gate)
                File.AppendAllText(_path, sb.ToString());
        }
        catch (Exception ex)
        {
            _enabled = false;
            UnityEngine.Debug.LogError("[MoveTrace2972] cannot flush to " + _path + ": " + ex.Message);
        }
    }

#if UNITY_INCLUDE_TESTS
    internal static void ResetForTests()
    {
        lock (Gate)
        {
            Buffer.Clear();
            _dropped = 0;
        }

        _clickId = 0;
        _resolved = false;
        _enabled = false;
        _path = null;
        _monoOriginTicks = Stopwatch.GetTimestamp();
    }

    internal static int BufferedLineCount
    {
        get
        {
            lock (Gate)
                return Buffer.Count;
        }
    }

    internal static string[] CopyBufferedLinesForTests()
    {
        lock (Gate)
            return Buffer.ToArray();
    }
#endif
}