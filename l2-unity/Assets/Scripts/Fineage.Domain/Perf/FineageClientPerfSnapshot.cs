/// <summary>Immutable perf sample consumed by overlay + hitch logger.</summary>
public readonly struct FineageClientPerfSnapshot
{
    public readonly double FpsCurrent;
    public readonly double FpsAverage;

    public readonly FineageSlidingFrameStats.Summary FrameTimeWindow;

    public readonly FineageOptionalMetric CpuMainThreadMs;
    public readonly FineageOptionalMetric CpuRenderThreadMs;
    public readonly FineageOptionalMetric GpuFrameMs;

    public readonly FineageOptionalMetric DrawCalls;
    public readonly FineageOptionalMetric Batches;
    public readonly FineageOptionalMetric SetPassCalls;
    public readonly FineageOptionalMetric Triangles;

    public readonly FineageOptionalMetric ManagedUsedMb;
    public readonly FineageOptionalMetric ManagedReservedMb;
    public readonly FineageOptionalMetric GcAllocKbThisFrame;
    public readonly FineageOptionalMetric TotalUsedMb;
    public readonly FineageOptionalMetric SystemUsedMb;

    public readonly FineagePerfWorldContext World;

    public FineageClientPerfSnapshot(
        double fpsCurrent,
        double fpsAverage,
        FineageSlidingFrameStats.Summary frameTimeWindow,
        FineageOptionalMetric cpuMainThreadMs,
        FineageOptionalMetric cpuRenderThreadMs,
        FineageOptionalMetric gpuFrameMs,
        FineageOptionalMetric drawCalls,
        FineageOptionalMetric batches,
        FineageOptionalMetric setPassCalls,
        FineageOptionalMetric triangles,
        FineageOptionalMetric managedUsedMb,
        FineageOptionalMetric managedReservedMb,
        FineageOptionalMetric gcAllocKbThisFrame,
        FineageOptionalMetric totalUsedMb,
        FineageOptionalMetric systemUsedMb,
        FineagePerfWorldContext world)
    {
        FpsCurrent = fpsCurrent;
        FpsAverage = fpsAverage;
        FrameTimeWindow = frameTimeWindow;
        CpuMainThreadMs = cpuMainThreadMs;
        CpuRenderThreadMs = cpuRenderThreadMs;
        GpuFrameMs = gpuFrameMs;
        DrawCalls = drawCalls;
        Batches = batches;
        SetPassCalls = setPassCalls;
        Triangles = triangles;
        ManagedUsedMb = managedUsedMb;
        ManagedReservedMb = managedReservedMb;
        GcAllocKbThisFrame = gcAllocKbThisFrame;
        TotalUsedMb = totalUsedMb;
        SystemUsedMb = systemUsedMb;
        World = world;
    }
}