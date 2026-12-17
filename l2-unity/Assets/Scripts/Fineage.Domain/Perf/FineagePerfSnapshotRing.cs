using System;

/// <summary>Ring of recent snapshots for manual dumps (seconds of history at capture rate).</summary>
public sealed class FineagePerfSnapshotRing
{
    readonly FineageClientPerfSnapshot[] _slots;
    int _head;
    int _count;

    public FineagePerfSnapshotRing(int capacity)
    {
        if (capacity <= 0)
            throw new ArgumentOutOfRangeException(nameof(capacity));
        _slots = new FineageClientPerfSnapshot[capacity];
    }

    public int Capacity => _slots.Length;

    public void Push(in FineageClientPerfSnapshot snapshot)
    {
        _slots[_head] = snapshot;
        _head++;
        if (_head >= _slots.Length)
            _head = 0;
        if (_count < _slots.Length)
            _count++;
    }

    public int CopyInOrder(FineageClientPerfSnapshot[] destination)
    {
        if (destination == null)
            throw new ArgumentNullException(nameof(destination));
        int n = Math.Min(_count, destination.Length);
        if (n == 0)
            return 0;

        int oldest = _count < _slots.Length ? 0 : _head;
        for (int i = 0; i < n; i++)
        {
            int idx = oldest + i;
            if (idx >= _slots.Length)
                idx -= _slots.Length;
            destination[i] = _slots[idx];
        }

        return n;
    }
}