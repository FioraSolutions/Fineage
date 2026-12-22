using System;

/// <summary>Periodic summaries + per-hitch lines from the shared perf snapshot stream.</summary>
public sealed class FineagePerfHitchLogger
{
    readonly FineageHitchDetector _hitch;
    readonly FineageRotatingTextLog _log;
    readonly double _summaryIntervalSeconds;

    double _summaryAccumulator;
    string _lastHitchSignature = string.Empty;

    public FineagePerfHitchLogger(
        FineageHitchDetector hitch,
        FineageRotatingTextLog log,
        double summaryIntervalSeconds)
    {
        _hitch = hitch ?? throw new ArgumentNullException(nameof(hitch));
        _log = log ?? throw new ArgumentNullException(nameof(log));
        _summaryIntervalSeconds = summaryIntervalSeconds > 0 ? summaryIntervalSeconds : 8d;
    }

    public void Tick(double deltaSeconds, FineageClientPerfSnapshot snapshot, double frameMsThisFrame)
    {
        _summaryAccumulator += deltaSeconds;
        if (_summaryAccumulator >= _summaryIntervalSeconds)
        {
            _summaryAccumulator = 0d;
            _log.AppendLine(FineagePerfMetricsFormatter.FormatLogLine("[PerfSummary]", snapshot));
        }

        if (!_hitch.IsHitch(frameMsThisFrame))
            return;

        string sig = frameMsThisFrame.ToString("F1") + snapshot.World.StandingTile;
        if (sig == _lastHitchSignature)
            return;
        _lastHitchSignature = sig;

        string hitchLine = FineagePerfMetricsFormatter.FormatLogLine("[PerfHitch]", snapshot);
        hitchLine += " hitch_ms=" + frameMsThisFrame.ToString("0.##");
        _log.AppendLine(hitchLine);
    }

    public void WriteDumpHeader(string header) => _log.AppendLine(header);

    public void WriteDumpLine(string line) => _log.AppendLine(line);
}