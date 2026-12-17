using System;

/// <summary>Avg / max / p99 over a sorted scratch buffer (caller copies ring buffer first).</summary>
public static class FineageSlidingFrameStats
{
    public readonly struct Summary
    {
        public readonly double AverageMs;
        public readonly double MaxMs;
        public readonly double P99Ms;
        public readonly int SampleCount;

        public Summary(double averageMs, double maxMs, double p99Ms, int sampleCount)
        {
            AverageMs = averageMs;
            MaxMs = maxMs;
            P99Ms = p99Ms;
            SampleCount = sampleCount;
        }
    }

    public static Summary Compute(double[] scratch, int sampleCount)
    {
        if (scratch == null || sampleCount <= 0)
            return new Summary(0, 0, 0, 0);

        if (sampleCount > scratch.Length)
            sampleCount = scratch.Length;

        double sum = 0d;
        double max = 0d;
        for (int i = 0; i < sampleCount; i++)
        {
            double v = scratch[i];
            sum += v;
            if (v > max)
                max = v;
        }

        Array.Sort(scratch, 0, sampleCount);
        double p99 = PercentileSorted(scratch, sampleCount, 0.99d);
        return new Summary(sum / sampleCount, max, p99, sampleCount);
    }

    public static double PercentileSorted(double[] sorted, int count, double p)
    {
        if (sorted == null || count <= 0)
            return 0d;
        double rank = p * (count - 1);
        int lo = (int)Math.Floor(rank);
        int hi = (int)Math.Ceiling(rank);
        if (lo == hi)
            return sorted[lo];
        double frac = rank - lo;
        return sorted[lo] * (1d - frac) + sorted[hi] * frac;
    }
}