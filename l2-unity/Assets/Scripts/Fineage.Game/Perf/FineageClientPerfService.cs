using System;

/// <summary>Single perf metrics source for overlay, hitch log, and dumps (#2265).</summary>
public sealed class FineageClientPerfService : IDisposable
{
    public const int DefaultRingSecondsAt60Fps = 600;
    public const double DefaultHitchThresholdMs = 50d;
    public const double DefaultSummaryIntervalSeconds = 8d;

    readonly FineageMetricsRingBuffer _frameMsRing;
    readonly double[] _statsScratch;
    readonly FineageHitchDetector _hitch;
    readonly FineagePerfOverlayToggle _overlayToggle;
    readonly FineagePerfSnapshotRing _history;
    FineageClientPerfRecorder _recorder;
    FineagePerfHitchLogger _hitchLogger;

    FineageClientPerfSnapshot _latest;
    bool _loggingEnabled;
    double _historyPushAccumulator;
    const double HistoryCaptureIntervalSeconds = 0.5d;

    public FineageClientPerfService(
        int ringCapacity = 3600,
        FineagePerfOverlayToggle overlayToggle = null)
    {
        if (ringCapacity <= 0)
            ringCapacity = 3600;
        _frameMsRing = new FineageMetricsRingBuffer(ringCapacity);
        _statsScratch = new double[ringCapacity];
        _hitch = new FineageHitchDetector(DefaultHitchThresholdMs);
        _overlayToggle = overlayToggle ?? new FineagePerfOverlayToggle();
        _history = new FineagePerfSnapshotRing(Math.Max(120, ringCapacity / 120));
        _latest = default;
    }

    public FineagePerfOverlayToggle OverlayToggle => _overlayToggle;

    public bool LoggingEnabled
    {
        get => _loggingEnabled;
        set => _loggingEnabled = value;
    }

    public bool IsActive => _overlayToggle.Visible || _loggingEnabled;

    public FineageClientPerfSnapshot Latest => _latest;

    public void EnsureRecorder()
    {
        if (_recorder == null)
            _recorder = new FineageClientPerfRecorder();
    }

    public void ConfigureLogger(FineageRotatingTextLog log, double summaryIntervalSeconds = DefaultSummaryIntervalSeconds)
    {
        if (log == null)
        {
            _hitchLogger = null;
            return;
        }

        _hitchLogger = new FineagePerfHitchLogger(_hitch, log, summaryIntervalSeconds);
    }

    public void Tick(double deltaSeconds)
    {
        if (!IsActive)
            return;

        EnsureRecorder();

        _recorder.CaptureFrame(
            out double fpsCurrent,
            out FineageOptionalMetric cpuMain,
            out FineageOptionalMetric cpuRender,
            out FineageOptionalMetric gpu,
            out FineageOptionalMetric drawCalls,
            out FineageOptionalMetric batches,
            out FineageOptionalMetric setPass,
            out FineageOptionalMetric tris,
            out FineageOptionalMetric managedUsed,
            out FineageOptionalMetric managedReserved,
            out FineageOptionalMetric gcKb,
            out FineageOptionalMetric totalMb,
            out FineageOptionalMetric systemMb);

        double frameMs = _recorder.SampleFrameMs();
        _frameMsRing.Push(frameMs);

        int sampleCount = _frameMsRing.CopyOrdered(_statsScratch);
        FineageSlidingFrameStats.Summary windowStats = FineageSlidingFrameStats.Compute(_statsScratch, sampleCount);

        FineagePerfWorldContext world = FineageClientPerfContextRegistry.Resolve();
        _latest = new FineageClientPerfSnapshot(
            fpsCurrent,
            _recorder.SmoothedFps,
            windowStats,
            cpuMain,
            cpuRender,
            gpu,
            drawCalls,
            batches,
            setPass,
            tris,
            managedUsed,
            managedReserved,
            gcKb,
            totalMb,
            systemMb,
            world);

        if (_loggingEnabled && _hitchLogger != null)
            _hitchLogger.Tick(deltaSeconds, _latest, frameMs);

        _historyPushAccumulator += deltaSeconds;
        if (_historyPushAccumulator >= HistoryCaptureIntervalSeconds)
        {
            _historyPushAccumulator = 0d;
            _history.Push(_latest);
        }
    }

    public void DumpHistoryToLog()
    {
        if (_hitchLogger == null)
            return;

        var dump = new FineageClientPerfSnapshot[_history.Capacity];
        int n = _history.CopyInOrder(dump);
        _hitchLogger.WriteDumpHeader("[PerfDump] snapshots=" + n);
        for (int i = 0; i < n; i++)
            _hitchLogger.WriteDumpLine(FineagePerfMetricsFormatter.FormatLogLine("[PerfDumpRow]", dump[i]));
    }

    public void Dispose()
    {
        _recorder?.Dispose();
        _recorder = null;
    }

    public static FineageClientPerfService Shared { get; private set; }

    public static void Install(FineageClientPerfService service) => Shared = service;

    public static void Uninstall()
    {
        Shared?.Dispose();
        Shared = null;
    }
}