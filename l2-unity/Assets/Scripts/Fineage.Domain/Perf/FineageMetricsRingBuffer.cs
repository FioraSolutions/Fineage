using System;

/// <summary>Fixed-size ring buffer for frame ms samples (no per-frame allocations).</summary>
public sealed class FineageMetricsRingBuffer
{
    readonly double[] _samples;
    int _head;
    int _count;

    public FineageMetricsRingBuffer(int capacity)
    {
        if (capacity <= 0)
            throw new ArgumentOutOfRangeException(nameof(capacity));
        _samples = new double[capacity];
    }

    public int Capacity => _samples.Length;

    public int Count => _count;

    public void Clear()
    {
        _head = 0;
        _count = 0;
    }

    public void Push(double frameMs)
    {
        _samples[_head] = frameMs;
        _head++;
        if (_head >= _samples.Length)
            _head = 0;
        if (_count < _samples.Length)
            _count++;
    }

    /// <summary>Copy live window into <paramref name="destination"/> (newest last).</summary>
    public int CopyOrdered(double[] destination)
    {
        if (destination == null)
            throw new ArgumentNullException(nameof(destination));
        int n = Math.Min(_count, destination.Length);
        if (n == 0)
            return 0;

        int oldest = _count < _samples.Length ? 0 : _head;
        for (int i = 0; i < n; i++)
        {
            int idx = oldest + i;
            if (idx >= _samples.Length)
                idx -= _samples.Length;
            destination[i] = _samples[idx];
        }

        return n;
    }
}