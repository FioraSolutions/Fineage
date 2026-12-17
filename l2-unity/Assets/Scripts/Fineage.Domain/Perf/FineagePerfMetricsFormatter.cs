using System.Globalization;
using System.Text;

/// <summary>Text lines for overlay + file logs.</summary>
public static class FineagePerfMetricsFormatter
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static string FormatOverlayBlock(FineageClientPerfSnapshot s)
    {
        var sb = new StringBuilder(512);
        sb.Append("FPS ").Append(s.FpsCurrent.ToString("0", Inv));
        sb.Append(" (avg ").Append(s.FpsAverage.ToString("0", Inv)).Append(')');
        sb.AppendLine();
        sb.Append("Frame ").Append(s.FrameTimeWindow.AverageMs.ToString("0.0", Inv));
        sb.Append(" / p99 ").Append(s.FrameTimeWindow.P99Ms.ToString("0.0", Inv));
        sb.Append(" / max ").Append(s.FrameTimeWindow.MaxMs.ToString("0.0", Inv)).Append(" ms");
        sb.AppendLine();
        sb.Append("CPU main ").Append(FormatOptionalMs(s.CpuMainThreadMs));
        sb.Append(" | render ").Append(FormatOptionalMs(s.CpuRenderThreadMs));
        sb.Append(" | GPU ").Append(FormatOptionalMs(s.GpuFrameMs));
        sb.AppendLine();
        sb.Append("Draw ").Append(FormatOptionalInt(s.DrawCalls));
        sb.Append(" | batch ").Append(FormatOptionalInt(s.Batches));
        sb.Append(" | setpass ").Append(FormatOptionalInt(s.SetPassCalls));
        sb.Append(" | tris ").Append(FormatOptionalInt(s.Triangles));
        sb.AppendLine();
        sb.Append("Mem managed ").Append(FormatOptionalMb(s.ManagedUsedMb));
        sb.Append('/').Append(FormatOptionalMb(s.ManagedReservedMb));
        sb.Append(" MB | GC/frame ").Append(FormatOptionalKb(s.GcAllocKbThisFrame));
        sb.Append(" | total ").Append(FormatOptionalMb(s.TotalUsedMb));
        sb.Append(" MB");
        sb.AppendLine();
        sb.Append("Ent ").Append(s.World.SpawnedEntityCount);
        sb.Append(" spawned / ").Append(s.World.VisiblePawnCount).Append(" visible");
        sb.Append(" | ping ").Append(FormatOptionalMs(s.World.ZonePingMs));
        if (!string.IsNullOrEmpty(s.World.StandingTile))
        {
            sb.AppendLine();
            sb.Append("Tile ").Append(s.World.StandingTile);
            if (!string.IsNullOrEmpty(s.World.ActiveSceneName))
                sb.Append(" | scene ").Append(s.World.ActiveSceneName);
        }

        return sb.ToString();
    }

    public static string FormatLogLine(string tag, FineageClientPerfSnapshot s)
    {
        var sb = new StringBuilder(384);
        sb.Append(tag).Append(' ');
        sb.Append("fps=").Append(s.FpsCurrent.ToString("0.##", Inv));
        sb.Append(" frame_avg=").Append(s.FrameTimeWindow.AverageMs.ToString("0.##", Inv));
        sb.Append(" p99=").Append(s.FrameTimeWindow.P99Ms.ToString("0.##", Inv));
        sb.Append(" max=").Append(s.FrameTimeWindow.MaxMs.ToString("0.##", Inv));
        sb.Append(" cpu=").Append(FormatOptionalMs(s.CpuMainThreadMs));
        sb.Append(" gpu=").Append(FormatOptionalMs(s.GpuFrameMs));
        sb.Append(" gc_kb=").Append(FormatOptionalKb(s.GcAllocKbThisFrame));
        sb.Append(" ent=").Append(s.World.SpawnedEntityCount);
        sb.Append('/').Append(s.World.VisiblePawnCount);
        sb.Append(" ping=").Append(FormatOptionalMs(s.World.ZonePingMs));
        if (s.World.HasPlayerPosition)
        {
            sb.Append(" pos=(");
            sb.Append(s.World.PlayerX.ToString("0", Inv)).Append(',');
            sb.Append(s.World.PlayerY.ToString("0", Inv)).Append(',');
            sb.Append(s.World.PlayerZ.ToString("0", Inv)).Append(')');
        }

        if (!string.IsNullOrEmpty(s.World.StandingTile))
            sb.Append(" tile=").Append(s.World.StandingTile);
        return sb.ToString();
    }

    static string FormatOptionalMs(FineageOptionalMetric m) =>
        m.HasValue ? m.Value.ToString("0.##", Inv) : "N/A";

    static string FormatOptionalMb(FineageOptionalMetric m) =>
        m.HasValue ? m.Value.ToString("0.#", Inv) : "N/A";

    static string FormatOptionalKb(FineageOptionalMetric m) =>
        m.HasValue ? m.Value.ToString("0.#", Inv) : "N/A";

    static string FormatOptionalInt(FineageOptionalMetric m) =>
        m.HasValue ? ((long)m.Value).ToString(Inv) : "N/A";
}