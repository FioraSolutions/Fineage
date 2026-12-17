using System;

/// <summary>Visible pawn count from <see cref="VisibilityManager"/> (no scene scans).</summary>
public static class FineageVisibilityPawnCountRegistry
{
    static Func<int> _read;

    public static void Bind(Func<int> read) => _read = read;

    public static void Clear() => _read = null;

    public static int Read() => _read != null ? _read() : 0;
}