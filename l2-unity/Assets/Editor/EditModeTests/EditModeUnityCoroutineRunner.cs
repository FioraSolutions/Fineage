#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Drives nested production coroutines from EditMode <see cref="UnityEngine.TestTools.UnityTestAttribute"/>
/// tests. Yields only <c>null</c> to Unity; handles all other yield instructions on an internal stack.
/// </summary>
public static class EditModeUnityCoroutineRunner
{
    public sealed class Run
    {
        public Exception MoveNextException { get; internal set; }
        public bool IsFinished { get; internal set; }
        public object LastYield { get; internal set; }
        public string CoroutineName { get; set; }
        public string Tile { get; set; }
    }

    public static IEnumerator AdvanceUntilDone(
        IEnumerator root,
        Run run,
        float timeoutSeconds = 60f,
        string coroutineName = null,
        string tile = null)
    {
        if (root == null)
        {
            run.IsFinished = true;
            yield break;
        }

        run.CoroutineName = coroutineName;
        run.Tile = tile;

        var stack = new Stack<IEnumerator>();
        stack.Push(root);
        var stopwatch = Stopwatch.StartNew();

        while (stack.Count > 0)
        {
            if (stopwatch.Elapsed.TotalSeconds >= timeoutSeconds)
            {
                object lastYield = run.LastYield;
                string lastYieldType = lastYield == null ? "null" : lastYield.GetType().FullName;
                DisposeStack(stack);
                throw new TimeoutException(
                    "EditMode coroutine '"
                    + (coroutineName ?? "(unknown)")
                    + "' did not finish within "
                    + timeoutSeconds
                    + "s. Last yield: "
                    + lastYieldType
                    + (tile != null ? ". Tile: " + tile : string.Empty)
                    + ".");
            }

            IEnumerator current = stack.Peek();
            bool hasNext;
            try
            {
                hasNext = current.MoveNext();
            }
            catch (Exception ex)
            {
                run.MoveNextException = ex;
                DisposeStack(stack);
                run.IsFinished = true;
                yield break;
            }

            if (!hasNext)
            {
                stack.Pop();
                if (current is IDisposable disposable)
                    disposable.Dispose();
                continue;
            }

            object yielded = current.Current;
            run.LastYield = yielded;

            if (yielded is IEnumerator nested)
            {
                stack.Push(nested);
                continue;
            }

            if (NeedsFrameWait(yielded))
            {
                yield return null;
                PumpPlayerLoopInBatchMode();
                continue;
            }

            ThrowForUnexpectedYield(yielded);
        }

        run.IsFinished = true;
    }

    static bool NeedsFrameWait(object yielded)
    {
        if (yielded == null)
            return true;

        if (yielded is AsyncOperation asyncOperation)
            return !asyncOperation.isDone;

        if (yielded is ResourceRequest resourceRequest)
            return !resourceRequest.isDone;

        if (IsAsyncInstantiateOperation(yielded, out bool instantiateDone))
            return !instantiateDone;

        if (yielded is CustomYieldInstruction customYield)
            return customYield.keepWaiting;

        if (yielded is YieldInstruction)
            return true;

        ThrowForUnexpectedYield(yielded);
        return false;
    }

    static bool IsAsyncInstantiateOperation(object yielded, out bool isDone)
    {
        isDone = true;
        Type type = yielded.GetType();
        string name = type.FullName ?? type.Name;
        if (name.IndexOf("AsyncInstantiateOperation", StringComparison.Ordinal) < 0)
            return false;

        PropertyInfo property = type.GetProperty("isDone");
        if (property == null || property.PropertyType != typeof(bool))
            throw new InvalidOperationException("AsyncInstantiateOperation type has no bool isDone property.");

        isDone = (bool)property.GetValue(yielded);
        return true;
    }

    static void ThrowForUnexpectedYield(object yielded)
    {
        string typeName = yielded == null ? "null" : yielded.GetType().FullName ?? yielded.GetType().Name;
        throw new InvalidOperationException(
            "EditModeUnityCoroutineRunner does not support yield type '" + typeName + "'.");
    }

    internal static void PumpPlayerLoopInBatchMode()
    {
        if (Application.isBatchMode)
            EditorApplication.QueuePlayerLoopUpdate();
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
#endif