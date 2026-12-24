using System.Collections;
using System.Collections.Generic;

/// <summary>
/// Drills into nested <see cref="IEnumerator"/> graphs (e.g. <c>yield return OtherCoroutine()</c>).
/// </summary>
public static class NestedCoroutineRunner
{
    public static IEnumerator RunToEnd(IEnumerator root)
    {
        if (root == null)
            yield break;

        var stack = new Stack<IEnumerator>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            IEnumerator current = stack.Peek();
            bool hasNext;
            hasNext = current.MoveNext();
            if (!hasNext)
            {
                stack.Pop();
                continue;
            }

            if (current.Current is IEnumerator nested)
            {
                stack.Push(nested);
                continue;
            }

            if (current.Current != null)
                yield return current.Current;
        }
    }

    /// <summary>Runs a nested coroutine graph synchronously (EditMode / sync startup chunks).</summary>
    public static void RunToEndSynchronously(IEnumerator root)
    {
        if (root == null)
            return;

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
                stack.Push(nested);
        }
    }
}