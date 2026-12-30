#if UNITY_EDITOR
using System;
using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>EditMode driver regression tests (#3089).</summary>
public sealed class EditModeUnityCoroutineRunnerTests
{
    const string ProbePrefabPath =
        "Assets/Editor/EditModeTests/TestAssets/EditModeAsyncInstantiateProbe.prefab";

    [UnityTest]
    public IEnumerator InstantiateAsync_yield_return_null_advances_in_batchmode()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ProbePrefabPath);
        Assume.That(prefab, Is.Not.Null, "Instantiate probe prefab must exist at " + ProbePrefabPath);

        AsyncInstantiateOperation<GameObject> op = UnityEngine.Object.InstantiateAsync(prefab);
        var frameStopwatch = System.Diagnostics.Stopwatch.StartNew();
        const float frameBudgetSeconds = 30f;
        while (!op.isDone && frameStopwatch.Elapsed.TotalSeconds < frameBudgetSeconds)
        {
            yield return null;
            EditModeUnityCoroutineRunner.PumpPlayerLoopInBatchMode();
        }

        Assert.IsTrue(op.isDone, "InstantiateAsync must complete in EditMode batchmode within " + frameBudgetSeconds + "s");
        GameObject instance = op.Result[0];
        Assert.IsNotNull(instance, "InstantiateAsync result instance must exist");
        UnityEngine.Object.DestroyImmediate(instance);
    }

    [UnityTest]
    public IEnumerator InstantiateAsync_finishes_through_edit_mode_runner_and_object_exists()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ProbePrefabPath);
        Assume.That(prefab, Is.Not.Null);

        GameObject created = null;
        var run = new EditModeUnityCoroutineRunner.Run();
        IEnumerator driver = EditModeUnityCoroutineRunner.AdvanceUntilDone(
            InstantiateProbeAsync(prefab, result => created = result),
            run,
            timeoutSeconds: 60f,
            coroutineName: "InstantiateProbeAsync");

        while (driver.MoveNext())
            yield return driver.Current;

        Assert.IsTrue(run.IsFinished);
        Assert.IsNull(run.MoveNextException);
        Assert.IsNotNull(created);
        UnityEngine.Object.DestroyImmediate(created);
    }

    [UnityTest]
    public IEnumerator Infinite_coroutine_throws_timeout_with_one_second_limit()
    {
        var run = new EditModeUnityCoroutineRunner.Run();
        IEnumerator driver = EditModeUnityCoroutineRunner.AdvanceUntilDone(
            InfiniteNullCoroutine(),
            run,
            timeoutSeconds: 1f,
            coroutineName: "InfiniteNullCoroutine");

        TimeoutException timeout = null;
        try
        {
            while (driver.MoveNext())
                yield return driver.Current;
        }
        catch (TimeoutException ex)
        {
            timeout = ex;
        }

        Assert.IsNotNull(timeout);
        StringAssert.Contains("InfiniteNullCoroutine", timeout.Message);
    }

    [UnityTest]
    public IEnumerator After_timeout_inner_and_outer_finally_blocks_ran()
    {
        var probe = new FinallyProbeState();
        IEnumerator root = FinallyProbeCoroutine(probe);

        var run = new EditModeUnityCoroutineRunner.Run();
        IEnumerator driver = EditModeUnityCoroutineRunner.AdvanceUntilDone(
            root,
            run,
            timeoutSeconds: 1f,
            coroutineName: "FinallyProbeCoroutine");

        try
        {
            while (driver.MoveNext())
                yield return driver.Current;
        }
        catch (TimeoutException)
        {
        }

        Assert.IsTrue(probe.InnerFinally, "disposing the inner iterator must run its finally block");
        Assert.IsTrue(probe.OuterFinally, "disposing the outer iterator must run its finally block");
    }

    [UnityTest]
    public IEnumerator Error_in_inner_coroutine_reaches_run_MoveNextException()
    {
        var run = new EditModeUnityCoroutineRunner.Run();
        IEnumerator driver = EditModeUnityCoroutineRunner.AdvanceUntilDone(
            OuterThrowsFromInner(),
            run,
            timeoutSeconds: 5f,
            coroutineName: "OuterThrowsFromInner");

        while (driver.MoveNext())
            yield return driver.Current;

        Assert.IsTrue(run.IsFinished);
        Assert.IsNotNull(run.MoveNextException);
        Assert.IsInstanceOf<InvalidOperationException>(run.MoveNextException);
        StringAssert.Contains("inner-coroutine-failure", run.MoveNextException.Message);
    }

    [UnityTest]
    public IEnumerator Unknown_yield_type_throws_clear_error()
    {
        var run = new EditModeUnityCoroutineRunner.Run();
        IEnumerator driver = EditModeUnityCoroutineRunner.AdvanceUntilDone(
            YieldUnexpectedBoxedInt(),
            run,
            timeoutSeconds: 5f,
            coroutineName: "YieldUnexpectedBoxedInt");

        InvalidOperationException failure = null;
        try
        {
            while (driver.MoveNext())
                yield return driver.Current;
        }
        catch (InvalidOperationException ex)
        {
            failure = ex;
        }

        Assert.IsNotNull(failure);
        StringAssert.Contains("does not support yield type", failure.Message);
        StringAssert.Contains("Int32", failure.Message);
    }

    static IEnumerator InstantiateProbeAsync(GameObject prefab, Action<GameObject> onCreated)
    {
        AsyncInstantiateOperation<GameObject> op = UnityEngine.Object.InstantiateAsync(prefab);
        yield return op;
        GameObject go = op.Result != null && op.Result.Count > 0 ? op.Result[0] : null;
        onCreated(go);
    }

    static IEnumerator InfiniteNullCoroutine()
    {
        while (true)
            yield return null;
    }

    sealed class FinallyProbeState
    {
        public bool OuterFinally;
        public bool InnerFinally;
    }

    static IEnumerator FinallyProbeCoroutine(FinallyProbeState probe)
    {
        IEnumerator Inner()
        {
            try
            {
                while (true)
                    yield return null;
            }
            finally
            {
                probe.InnerFinally = true;
            }
        }

        try
        {
            yield return Inner();
        }
        finally
        {
            probe.OuterFinally = true;
        }
    }

    static IEnumerator OuterThrowsFromInner()
    {
        yield return Inner();

        IEnumerator Inner()
        {
            throw new InvalidOperationException("inner-coroutine-failure");
#pragma warning disable CS0162
            yield break;
#pragma warning restore CS0162
        }
    }

    static IEnumerator YieldUnexpectedBoxedInt()
    {
        yield return 42;
    }
}
#endif