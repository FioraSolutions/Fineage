using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

/// <summary>
/// Drills into nested <see cref="IEnumerator"/> graphs (e.g. <c>yield return OtherCoroutine()</c>).
/// </summary>
public static class NestedCoroutineRunner
{
    const double SyncWallClockSeconds = 300d;

    /// <summary>Unwraps nested coroutines for tests; yields every leaf value including null.</summary>
    public static IEnumerator Flatten(IEnumerator root)
    {
        if (root == null)
            yield break;

        var stack = new Stack<IEnumerator>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            IEnumerator current = stack.Peek();
            if (!current.MoveNext())
            {
                stack.Pop();
                continue;
            }

            if (current.Current is IEnumerator nested)
            {
                stack.Push(nested);
                continue;
            }

            yield return current.Current;
        }
    }

    /// <summary>
    /// Runs a nested coroutine graph synchronously (EditMode / sync startup chunks).
    /// Only supports <c>yield return null</c> waits that resolve without the Unity player loop
    /// (e.g. <see cref="BackgroundTableParseHost"/> waiting on <see cref="Task"/> workers).
    /// Unity async yields must use <c>EditModeUnityCoroutineRunner</c> in EditMode tests.
    /// </summary>
    public static void RunToEndSynchronously(IEnumerator root)
    {
        if (root == null)
            return;

        var stopwatch = Stopwatch.StartNew();
        var stack = new Stack<IEnumerator>();
        stack.Push(root);
        try
        {
            while (stack.Count > 0)
            {
                if (stopwatch.Elapsed.TotalSeconds >= SyncWallClockSeconds)
                {
                    throw new TimeoutException(
                        "RunToEndSynchronously exceeded "
                        + SyncWallClockSeconds
                        + "s (likely a Unity async yield — use EditModeUnityCoroutineRunner in EditMode tests).");
                }

                IEnumerator current = stack.Peek();
                if (!current.MoveNext())
                {
                    stack.Pop();
                    if (current is IDisposable disposable)
                        disposable.Dispose();
                    continue;
                }

                if (current.Current is IEnumerator nested)
                {
                    stack.Push(nested);
                    continue;
                }

                if (current.Current == null)
                    continue;

                if (!IsUnityYieldInstructionComplete(current.Current))
                {
                    throw new InvalidOperationException(
                        "RunToEndSynchronously cannot advance Unity yield type '"
                        + current.Current.GetType().FullName
                        + "'. Use EditModeUnityCoroutineRunner for EditMode tests or StartCoroutine at runtime.");
                }
            }
        }
        catch
        {
            DisposeStack(stack);
            throw;
        }
    }

    static bool IsUnityYieldInstructionComplete(object yielded)
    {
        if (yielded is CustomYieldInstruction custom)
            return !custom.keepWaiting;

        if (yielded is AsyncOperation asyncOperation)
            return asyncOperation.isDone;

        if (yielded is ResourceRequest resourceRequest)
            return resourceRequest.isDone;

        string typeName = yielded.GetType().FullName ?? yielded.GetType().Name;
        if (typeName.IndexOf("AsyncInstantiateOperation", StringComparison.Ordinal) >= 0)
        {
            var isDoneProperty = yielded.GetType().GetProperty("isDone");
            if (isDoneProperty != null && isDoneProperty.PropertyType == typeof(bool))
                return (bool)isDoneProperty.GetValue(yielded);
        }

        throw new InvalidOperationException(
            "RunToEndSynchronously encountered unexpected yield type '" + typeName + "'.");
    }

    static void DisposeStack(Stack<IEnumerator> stack)
    {
        while (stack.Count > 0)
        {
            IEnumerator enumerator = stack.Pop();
            if (enumerator is IDisposable disposable)
                disposable.Dispose();
        }
    }
}