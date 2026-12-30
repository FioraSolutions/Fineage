using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>#2718 shared EditMode helpers (logs, scenes, coroutine advancement).</summary>
static class SceneLoader2718EditModeTestHelpers
{
    const BindingFlags InstanceAny = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    /// <summary>
    /// Missing static mesh imports during real listed-tile loads (e.g. dion_grass012).
    /// https://github.com/FioraSolutions/Fineage/issues/3094
    /// </summary>
    public static readonly Regex InterludeDecoStaticMeshMissingRegex = new Regex(
        "\\[Interlude deco\\].*StaticMesh resource missing",
        RegexOptions.Compiled);

    public static void ResetSceneLoaderStaticState()
    {
        SceneLoader._instance = null;
    }

    public static IEnumerator AdvanceCoroutine(
        IEnumerator root,
        EditModeUnityCoroutineRunner.Run run = null,
        string coroutineName = null,
        string tile = null,
        float timeoutSeconds = 60f)
    {
        run ??= new EditModeUnityCoroutineRunner.Run();
        IEnumerator driver = EditModeUnityCoroutineRunner.AdvanceUntilDone(
            root,
            run,
            timeoutSeconds,
            coroutineName,
            tile);
        while (driver.MoveNext())
            yield return driver.Current;
    }

    /// <summary>
    /// Runs a real listed-tile load while permitting only <see cref="InterludeDecoStaticMeshMissingRegex"/> errors.
    /// </summary>
    public static IEnumerator AdvanceCoroutineAllowingInterludeDecoMissingOnly(
        IEnumerator root,
        EditModeUnityCoroutineRunner.Run run,
        string coroutineName,
        string tile,
        string requiredBrokenTileErrorMessage = null,
        float timeoutSeconds = 60f)
    {
        var collector = new CapturedLogCollector();
        collector.Start();
        bool priorIgnore = LogAssert.ignoreFailingMessages;
        LogAssert.ignoreFailingMessages = true;
        try
        {
            yield return AdvanceCoroutine(root, run, coroutineName, tile, timeoutSeconds);
        }
        finally
        {
            LogAssert.ignoreFailingMessages = priorIgnore;
            collector.Stop();
        }

        if (requiredBrokenTileErrorMessage != null)
            collector.AssertBrokenTileErrorOnceAndOnlyDecoMissingOtherwise(requiredBrokenTileErrorMessage);
        else
            collector.AssertOnlyInterludeDecoMissingErrors();
    }

    /// <summary>Pumps the runner for up to <paramref name="maxFrameYields"/> Unity frame waits, then stops.</summary>
    public static IEnumerator AdvanceCoroutineForFrameYields(
        IEnumerator root,
        EditModeUnityCoroutineRunner.Run run,
        int maxFrameYields,
        string coroutineName,
        string tile,
        float timeoutSeconds = 60f)
    {
        if (run == null)
            throw new ArgumentNullException(nameof(run));

        bool priorIgnore = LogAssert.ignoreFailingMessages;
        LogAssert.ignoreFailingMessages = true;
        try
        {
            IEnumerator driver = EditModeUnityCoroutineRunner.AdvanceUntilDone(
                root,
                run,
                timeoutSeconds,
                coroutineName,
                tile);
            int frameYields = 0;
            while (driver.MoveNext())
            {
                yield return driver.Current;
                if (!run.IsFinished && driver.Current == null)
                {
                    frameYields++;
                    if (frameYields >= maxFrameYields)
                        yield break;
                }
            }
        }
        finally
        {
            LogAssert.ignoreFailingMessages = priorIgnore;
        }
    }

    public static void ResetAfterInterruptedCoroutine(SceneLoader loader)
    {
        MapTileStreamingEditModeTestHooks.Reset();
        if (loader != null)
            SetInstanceField(loader, "_streamingBusy", false);
        ResetSceneLoaderStaticState();
    }

    public static void CloseAllAdditiveScenesAtPath(string scenePath)
    {
        for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (scene.isLoaded && scene.path == scenePath)
                EditorSceneManager.CloseScene(scene, removeScene: true);
        }
    }

    public static void RestoreLogAssertIgnoreFailingMessages()
    {
        LogAssert.ignoreFailingMessages = false;
    }

    public static void PerformPostUnityTestCleanup(string gameScenePath, SceneLoader loader)
    {
        RestoreLogAssertIgnoreFailingMessages();
        MapTileStreamingEditModeTestHooks.Reset();
        AppFlow.CancelActiveWorldEntry();
        if (loader != null)
            SetInstanceField(loader, "_streamingBusy", false);
        CloseAllAdditiveScenesAtPath(gameScenePath);
        ResetSceneLoaderStaticState();
    }

    public static void ExpectMissingStandingTileLogs(string tileId)
    {
        LogAssert.Expect(LogType.Error, ZoneFogMapMissingRegex(tileId));
        LogAssert.Expect(LogType.Error, ZoneFogBodyMissingRegex(tileId, "NSun"));
        LogAssert.Expect(LogType.Error, ZoneFogBodyMissingRegex(tileId, "NMoon"));
        LogAssert.Expect(LogType.Error, MapTileMissingRegex(tileId));
    }

    static Regex ZoneFogMapMissingRegex(string tileId) =>
        new Regex("\\[ZoneFog\\] map " + Regex.Escape(tileId) + " missing$");

    static Regex ZoneFogBodyMissingRegex(string tileId, string body) =>
        new Regex("\\[ZoneFog\\] map " + Regex.Escape(tileId) + " " + body + " missing$");

    static Regex MapTileMissingRegex(string tileId) =>
        new Regex("Map tile '" + Regex.Escape(tileId) + "' is missing\\.");

    static void SetInstanceField(object target, string name, object value) =>
        target.GetType().GetField(name, InstanceAny)?.SetValue(target, value);

    public sealed class CapturedLogCollector
    {
        readonly List<(LogType type, string message)> _entries = new List<(LogType, string)>();
        bool _subscribed;

        public void Start()
        {
            if (_subscribed)
                return;
            Application.logMessageReceived += OnLog;
            _subscribed = true;
        }

        public void Stop()
        {
            if (!_subscribed)
                return;
            Application.logMessageReceived -= OnLog;
            _subscribed = false;
        }

        void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                _entries.Add((type, condition));
        }

        public void AssertBrokenTileErrorOnceAndOnlyDecoMissingOtherwise(
            string brokenTileFailureMessage)
        {
            int brokenTileErrors = 0;
            foreach ((LogType type, string message) in _entries)
            {
                if (type == LogType.Exception)
                    Assert.Fail("Unexpected log exception during real tile load: " + message);

                if (message == brokenTileFailureMessage)
                {
                    brokenTileErrors++;
                    continue;
                }

                if (!InterludeDecoStaticMeshMissingRegex.IsMatch(message))
                    Assert.Fail("Unexpected error during real tile load: " + message);
            }

            Assert.AreEqual(
                1,
                brokenTileErrors,
                "Expected exactly one broken-tile failure error ('"
                    + brokenTileFailureMessage
                    + "') among captured logs.");
        }

        public void AssertOnlyInterludeDecoMissingErrors()
        {
            foreach ((LogType type, string message) in _entries)
            {
                if (type == LogType.Exception)
                    Assert.Fail("Unexpected log exception during real tile load: " + message);

                if (!InterludeDecoStaticMeshMissingRegex.IsMatch(message))
                    Assert.Fail("Unexpected error during real tile load: " + message);
            }
        }
    }
}