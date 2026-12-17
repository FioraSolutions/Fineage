using System;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Unity ProfilerRecorder + FrameTimingManager sampling.</summary>
public sealed class FineageClientPerfRecorder : IDisposable
{
    readonly ProfilerRecorder _mainThread;
    readonly ProfilerRecorder _renderThread;
    readonly ProfilerRecorder _drawCalls;
    readonly ProfilerRecorder _batches;
    readonly ProfilerRecorder _setPass;
    readonly ProfilerRecorder _triangles;
    readonly ProfilerRecorder _gcAlloc;
    readonly ProfilerRecorder _totalUsed;
    readonly ProfilerRecorder _systemUsed;
    readonly ProfilerRecorder _gcUsed;
    readonly ProfilerRecorder _gcReserved;

    readonly FrameTiming[] _frameTimings = new FrameTiming[4];
    double _smoothedFps;

    public FineageClientPerfRecorder()
    {
        _mainThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 1);
        _renderThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Render Thread", 1);
        _drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count", 1);
        _batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count", 1);
        _setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count", 1);
        _triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count", 1);
        _gcAlloc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 1);
        _totalUsed = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory", 1);
        _systemUsed = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "System Used Memory", 1);
        _gcUsed = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Used Memory", 1);
        _gcReserved = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Reserved Memory", 1);
    }

    public void Dispose()
    {
        _mainThread.Dispose();
        _renderThread.Dispose();
        _drawCalls.Dispose();
        _batches.Dispose();
        _setPass.Dispose();
        _triangles.Dispose();
        _gcAlloc.Dispose();
        _totalUsed.Dispose();
        _systemUsed.Dispose();
        _gcUsed.Dispose();
        _gcReserved.Dispose();
    }

    public double SampleFrameMs() => Time.unscaledDeltaTime * 1000d;

    public void CaptureFrame(
        out double fpsCurrent,
        out FineageOptionalMetric cpuMainMs,
        out FineageOptionalMetric cpuRenderMs,
        out FineageOptionalMetric gpuMs,
        out FineageOptionalMetric drawCalls,
        out FineageOptionalMetric batches,
        out FineageOptionalMetric setPass,
        out FineageOptionalMetric triangles,
        out FineageOptionalMetric managedUsedMb,
        out FineageOptionalMetric managedReservedMb,
        out FineageOptionalMetric gcAllocKb,
        out FineageOptionalMetric totalUsedMb,
        out FineageOptionalMetric systemUsedMb)
    {
        double frameMs = SampleFrameMs();
        fpsCurrent = frameMs > 0.001d ? 1000d / frameMs : 0d;
        _smoothedFps = _smoothedFps <= 0d ? fpsCurrent : _smoothedFps * 0.88d + fpsCurrent * 0.12d;

        cpuMainMs = ReadNanosecondsAsMs(_mainThread);
        cpuRenderMs = ReadNanosecondsAsMs(_renderThread);
        drawCalls = ReadAsCount(_drawCalls);
        batches = ReadAsCount(_batches);
        setPass = ReadAsCount(_setPass);
        triangles = ReadAsCount(_triangles);
        gcAllocKb = ReadBytesAsKb(_gcAlloc);
        totalUsedMb = ReadBytesAsMb(_totalUsed);
        systemUsedMb = ReadBytesAsMb(_systemUsed);
        managedUsedMb = ReadBytesAsMb(_gcUsed);
        managedReservedMb = ReadBytesAsMb(_gcReserved);

        gpuMs = FineageOptionalMetric.Unavailable;
        FrameTimingManager.CaptureFrameTimings();
        uint count = FrameTimingManager.GetLatestTimings((uint)_frameTimings.Length, _frameTimings);
        if (count > 0)
        {
            double g = _frameTimings[0].gpuFrameTime;
            if (g > 0d)
                gpuMs = FineageOptionalMetric.From(g);
            double cpuFromTiming = _frameTimings[0].cpuFrameTime;
            if (cpuFromTiming > 0d && !cpuMainMs.HasValue)
                cpuMainMs = FineageOptionalMetric.From(cpuFromTiming);
        }
    }

    public double SmoothedFps => _smoothedFps;

    static FineageOptionalMetric ReadNanosecondsAsMs(ProfilerRecorder recorder)
    {
        if (!recorder.Valid || recorder.Count == 0)
            return FineageOptionalMetric.Unavailable;
        return FineageOptionalMetric.From(recorder.LastValue / 1000000d);
    }

    static FineageOptionalMetric ReadAsCount(ProfilerRecorder recorder)
    {
        if (!recorder.Valid || recorder.Count == 0)
            return FineageOptionalMetric.Unavailable;
        return FineageOptionalMetric.From(recorder.LastValue);
    }

    static FineageOptionalMetric ReadBytesAsMb(ProfilerRecorder recorder)
    {
        if (!recorder.Valid || recorder.Count == 0)
            return FineageOptionalMetric.Unavailable;
        return FineageOptionalMetric.From(recorder.LastValue / (1024d * 1024d));
    }

    static FineageOptionalMetric ReadBytesAsKb(ProfilerRecorder recorder)
    {
        if (!recorder.Valid || recorder.Count == 0)
            return FineageOptionalMetric.Unavailable;
        return FineageOptionalMetric.From(recorder.LastValue / 1024d);
    }
}