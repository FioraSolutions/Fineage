using System;
using System.IO;

/// <summary>Append-only log with size-based rotation (testable, no Unity).</summary>
public sealed class FineageRotatingTextLog
{
    readonly string _path;
    readonly long _maxBytes;
    readonly int _maxRotations;

    public FineageRotatingTextLog(string path, long maxBytes, int maxRotations)
    {
        if (string.IsNullOrEmpty(path))
            throw new ArgumentException("path required", nameof(path));
        _path = path;
        _maxBytes = maxBytes;
        _maxRotations = maxRotations;
    }

    public string Path => _path;

    public void AppendLine(string line)
    {
        if (line == null)
            return;

        string dir = System.IO.Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        RotateIfNeeded();
        File.AppendAllText(_path, line + "\n");
    }

    public void RotateIfNeeded()
    {
        if (!File.Exists(_path))
            return;

        FileInfo info = new FileInfo(_path);
        if (info.Length < _maxBytes)
            return;

        int slot = 1;
        while (slot <= _maxRotations && File.Exists(_path + "." + slot))
            slot++;
        if (slot > _maxRotations)
            return;

        try
        {
            File.Move(_path, _path + "." + slot);
        }
        catch
        {
            /* best-effort */
        }
    }
}