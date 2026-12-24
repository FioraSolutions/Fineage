using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;

/// <summary>
/// Runs discrete startup chunks across frames so audio and first paint are not
/// starved on the same frame as heavy table parsing (#2762).
/// </summary>
public static class LoginStartupRunner
{
    public readonly struct WorkChunk
    {
        public WorkChunk(string id, Action execute)
        {
            if (string.IsNullOrEmpty(id))
                throw new ArgumentException("Login startup chunk id is required.", nameof(id));
            Id = id;
            Execute = execute ?? throw new ArgumentNullException(nameof(execute));
        }

        public string Id { get; }
        public Action Execute { get; }
    }

    public static IEnumerator RunChunks(IReadOnlyList<WorkChunk> chunks, float maxMillisecondsPerFrame)
    {
        if (chunks == null)
            throw new ArgumentNullException(nameof(chunks));
        if (maxMillisecondsPerFrame <= 0f)
            throw new ArgumentOutOfRangeException(nameof(maxMillisecondsPerFrame));

        Stopwatch frame = new Stopwatch();
        for (int i = 0; i < chunks.Count; i++)
        {
            frame.Restart();
            chunks[i].Execute();
            if (frame.Elapsed.TotalMilliseconds >= maxMillisecondsPerFrame)
                yield return null;
        }
    }

    public static IEnumerator WaitUntilWorldReady()
    {
        while (!LoginPresentationGate.IsWorldReady)
            yield return null;
    }

    public static IEnumerator WaitUntilPresentationAudioAllowed()
    {
        while (!LoginPresentationGate.IsPresentationAudioAllowed)
            yield return null;
    }
}