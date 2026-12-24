using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

/// <summary>
/// Runs discrete startup chunks across frames so audio and first paint are not
/// starved on the same frame as heavy table parsing (#2762).
/// </summary>
public static class LoginStartupRunner
{
    public const string SkillAnimationInitializeChunkId = "skillAnimDatabase.Initialize";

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

    public sealed class ChunkRunReport
    {
        public bool Completed { get; internal set; }
        public bool Failed { get; internal set; }
        public string FailedChunkId { get; internal set; }
    }

    public static IEnumerator RunChunks(
        IReadOnlyList<WorkChunk> chunks,
        float maxMillisecondsPerFrame,
        ChunkRunReport report = null)
    {
        if (chunks == null)
            throw new ArgumentNullException(nameof(chunks));
        if (maxMillisecondsPerFrame <= 0f)
            throw new ArgumentOutOfRangeException(nameof(maxMillisecondsPerFrame));

        Stopwatch frame = Stopwatch.StartNew();
        for (int i = 0; i < chunks.Count; i++)
        {
            WorkChunk chunk = chunks[i];
            if (!TryExecuteChunk(chunk, out Exception error))
            {
                string message = "[" + chunk.Id + "] " + error.Message;
                Debug.LogError("[LoginStartup] chunk failed: " + message + "\n" + error);
                LoginPresentationGate.MarkStartupFailed(message);
                if (report != null)
                {
                    report.Failed = true;
                    report.FailedChunkId = chunk.Id;
                }

                break;
            }

            if (frame.Elapsed.TotalMilliseconds >= maxMillisecondsPerFrame)
            {
                yield return null;
                frame.Restart();
            }
        }

        if (report != null)
            report.Completed = true;
    }

    public static void ExecuteChunksSynchronously(IReadOnlyList<WorkChunk> chunks)
    {
        if (chunks == null)
            throw new ArgumentNullException(nameof(chunks));

        for (int i = 0; i < chunks.Count; i++)
        {
            if (!TryExecuteChunk(chunks[i], out Exception error))
            {
                string message = "[" + chunks[i].Id + "] " + error.Message;
                Debug.LogError("[LoginStartup] chunk failed: " + message + "\n" + error);
                LoginPresentationGate.MarkStartupFailed(message);
                return;
            }
        }
    }

    static bool TryExecuteChunk(WorkChunk chunk, out Exception error)
    {
        error = null;
        try
        {
            chunk.Execute();
            return true;
        }
        catch (Exception ex)
        {
            if (chunk.Id == SkillAnimationInitializeChunkId)
            {
                Debug.LogWarning(
                    "[LoginStartup] SkillAnimationDatabase.Initialize failed (non-fatal): " + ex.Message);
                return true;
            }

            error = ex;
            return false;
        }
    }

    public static IEnumerator WaitUntilWorldReady()
    {
        while (!LoginPresentationGate.IsWorldPhaseSettled)
            yield return null;
    }

    public static IEnumerator WaitUntilPresentationAudioAllowed()
    {
        while (!LoginPresentationGate.IsPresentationAudioAllowed
            && !LoginPresentationGate.HasStartupFailed)
            yield return null;

        if (LoginPresentationGate.HasStartupFailed
            && !LoginPresentationGate.IsPresentationAudioAllowed)
            LoginPresentationGate.AllowPresentationAudio();
    }
}