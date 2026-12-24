using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using Debug = UnityEngine.Debug;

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
            ExecuteAsync = null;
        }

        public WorkChunk(string id, Func<IEnumerator> executeAsync)
        {
            if (string.IsNullOrEmpty(id))
                throw new ArgumentException("Login startup chunk id is required.", nameof(id));
            Id = id;
            Execute = null;
            ExecuteAsync = executeAsync ?? throw new ArgumentNullException(nameof(executeAsync));
        }

        public string Id { get; }
        public Action Execute { get; }
        public Func<IEnumerator> ExecuteAsync { get; }
        public bool IsAsync => ExecuteAsync != null;
    }

    public static IEnumerator RunChunks(IReadOnlyList<WorkChunk> chunks, float maxMillisecondsPerFrame)
    {
        if (chunks == null)
            throw new ArgumentNullException(nameof(chunks));
        if (maxMillisecondsPerFrame <= 0f)
            throw new ArgumentOutOfRangeException(nameof(maxMillisecondsPerFrame));

        Stopwatch frame = Stopwatch.StartNew();
        for (int i = 0; i < chunks.Count; i++)
        {
            WorkChunk chunk = chunks[i];
            if (chunk.IsAsync)
            {
                IEnumerator async;
                try
                {
                    async = chunk.ExecuteAsync();
                }
                catch (Exception ex)
                {
                    if (!TryHandleNonFatalChunkFailure(chunk, ex))
                    {
                        FailChunk(chunk, ex);
                        yield break;
                    }

                    continue;
                }

                IEnumerator run = RunAsyncChunkWithFrameBudget(async, frame, maxMillisecondsPerFrame);
                while (true)
                {
                    bool hasNext;
                    try
                    {
                        hasNext = run.MoveNext();
                    }
                    catch (Exception ex)
                    {
                        if (!TryHandleNonFatalChunkFailure(chunk, ex))
                        {
                            FailChunk(chunk, ex);
                            yield break;
                        }

                        break;
                    }

                    if (!hasNext)
                        break;
                    yield return run.Current;
                }
            }
            else if (!TryExecuteChunk(chunk, out Exception error))
            {
                FailChunk(chunk, error);
                yield break;
            }

            if (frame.Elapsed.TotalMilliseconds >= maxMillisecondsPerFrame)
            {
                yield return null;
                frame.Restart();
            }
        }
    }

    static IEnumerator RunAsyncChunkWithFrameBudget(
        IEnumerator root,
        Stopwatch frame,
        float maxMillisecondsPerFrame)
    {
        if (root == null)
            yield break;

        var stack = new Stack<IEnumerator>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            IEnumerator current = stack.Peek();
            bool hasNext = current.MoveNext();
            if (!hasNext)
            {
                stack.Pop();
                continue;
            }

            if (current.Current is IEnumerator nested)
            {
                stack.Push(nested);
                if (frame.Elapsed.TotalMilliseconds >= maxMillisecondsPerFrame)
                {
                    yield return null;
                    frame.Restart();
                }

                continue;
            }

            yield return current.Current;
            frame.Restart();
        }
    }

    public static void ExecuteChunksSynchronously(IReadOnlyList<WorkChunk> chunks)
    {
        if (chunks == null)
            throw new ArgumentNullException(nameof(chunks));

        for (int i = 0; i < chunks.Count; i++)
        {
            WorkChunk chunk = chunks[i];
            if (chunk.IsAsync)
            {
                try
                {
                    IEnumerator async = chunk.ExecuteAsync();
                    NestedCoroutineRunner.RunToEndSynchronously(async);
                }
                catch (Exception ex)
                {
                    if (!TryHandleNonFatalChunkFailure(chunk, ex))
                    {
                        FailChunk(chunk, ex);
                        return;
                    }

                    continue;
                }

                continue;
            }

            if (!TryExecuteChunk(chunk, out Exception error))
            {
                FailChunk(chunk, error);
                return;
            }
        }
    }

    static void FailChunk(WorkChunk chunk, Exception ex)
    {
        string message = "[" + chunk.Id + "] " + ex.Message;
        Debug.LogError("[LoginStartup] chunk failed: " + message + "\n" + ex);
        LoginPresentationGate.MarkStartupFailed(message);
    }

    static bool TryHandleNonFatalChunkFailure(WorkChunk chunk, Exception ex)
    {
        if (chunk.Id != SkillAnimationInitializeChunkId)
            return false;
        Debug.LogWarning(
            "[LoginStartup] SkillAnimationDatabase.Initialize failed (non-fatal): " + ex.Message);
        return true;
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
            if (TryHandleNonFatalChunkFailure(chunk, ex))
                return true;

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