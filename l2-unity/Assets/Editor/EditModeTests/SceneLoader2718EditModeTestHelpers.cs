using System.Collections;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>#2718 shared LogAssert expectations for catalog-missing standing tiles.</summary>
static class SceneLoader2718EditModeTestHelpers
{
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
}