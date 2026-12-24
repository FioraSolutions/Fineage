using System;
using System.IO;
using UnityEngine;

public static partial class FineageLog
{
    public static void Exception(FineageLogCategory category, string where, Exception ex)
    {
        Write(FineageLogLevel.Error, category, "EXCEPTION at " + where + "\n" + ex);
    }

    public static string Prefix(FineageLogCategory category)
    {
        switch (category)
        {
            case FineageLogCategory.Lobby:
                return "[LOBBY]";
            case FineageLogCategory.LoginNet:
                return "[LoginNet]";
            case FineageLogCategory.GameNet:
                return "[GameNet]";
            case FineageLogCategory.Net:
                return "[Net]";
            case FineageLogCategory.Audio:
                return "[Audio]";
            default:
                return "[World]";
        }
    }

    static void Write(FineageLogLevel level, FineageLogCategory category, string message)
    {
        string line = Prefix(category) + " " + message;

        switch (level)
        {
            case FineageLogLevel.Error:
                UnityEngine.Debug.LogError(line);
                break;
            case FineageLogLevel.Warn:
                UnityEngine.Debug.LogWarning(line);
                break;
            default:
                UnityEngine.Debug.Log(line);
                break;
        }

        try
        {
            string path = L2DiagPaths.DiagFile(FileNameFor(category));
            if (string.IsNullOrEmpty(path))
                return;
            RotateIfNeeded(path);
            File.AppendAllText(
                path,
                DateTime.Now.ToString("HH:mm:ss.fff") + " " + level + " " + line + "\n");
        }
        catch
        {
            /* diag file is best-effort */
        }
    }

    static string FileNameFor(FineageLogCategory category)
    {
        switch (category)
        {
            case FineageLogCategory.Lobby:
            case FineageLogCategory.LoginNet:
                return "lobby-flow.txt";
            case FineageLogCategory.GameNet:
                return "game-net.txt";
            case FineageLogCategory.Net:
                return "net.txt";
            case FineageLogCategory.Audio:
                return "audio-trace.txt";
            default:
                return "world.txt";
        }
    }

    static void RotateIfNeeded(string path)
    {
        if (!File.Exists(path))
            return;
        FileInfo info = new FileInfo(path);
        if (info.Length < MaxFileBytes)
            return;

        int slot = 1;
        while (slot <= MaxRotations && File.Exists(path + "." + slot))
            slot++;
        // The lowest number is the start of the session. Never delete it.
        // Past the cap, keep appending to the live file.
        if (slot > MaxRotations)
            return;

        try
        {
            File.Move(path, path + "." + slot);
        }
        catch
        {
            /* keep the earlier chunks */
        }
    }
}
