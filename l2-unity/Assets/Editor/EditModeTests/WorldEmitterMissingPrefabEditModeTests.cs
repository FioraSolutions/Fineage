using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Missing world emitter prefabs log one error per distinct prefab class (not one session-wide line).
/// </summary>
public sealed class WorldEmitterMissingPrefabEditModeTests
{
    const string SentinelClassA = "we_editmode_missing_prefab_a_fin1872";
    const string SentinelClassB = "we_editmode_missing_prefab_b_fin1872";

    [Test]
    public void MissingPrefabMessageNamesTheGeneratorCommand()
    {
        string message = OfficialWorldEmitterPlayback.FormatMissingPrefabMessage(SentinelClassA);
        StringAssert.Contains("GenerateWorldMapEmittersCli", message);
        StringAssert.Contains("Logged once per missing emitter class", message);
        StringAssert.Contains(SentinelClassA, message);
        StringAssert.Contains(OfficialWorldEmitterPlayback.MissingPrefabGeneratorCommand, message);
    }

    [Test]
    public void Distinct_missing_emitter_classes_each_log_once_same_class_does_not_spam()
    {
        var go = new GameObject("world-emitter-playback-test");
        try
        {
            var playback = go.AddComponent<OfficialWorldEmitterPlayback>();
            MethodInfo note = typeof(OfficialWorldEmitterPlayback).GetMethod(
                "NoteMissingPrefab",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(note);

            LogAssert.Expect(LogType.Error, OfficialWorldEmitterPlayback.FormatMissingPrefabMessage(SentinelClassA));
            note.Invoke(playback, new object[] { SentinelClassA });
            note.Invoke(playback, new object[] { SentinelClassA });
            note.Invoke(playback, new object[] { SentinelClassA });

            LogAssert.Expect(LogType.Error, OfficialWorldEmitterPlayback.FormatMissingPrefabMessage(SentinelClassB));
            note.Invoke(playback, new object[] { SentinelClassB });

            LogAssert.NoUnexpectedReceived();
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void TrySpawn_logs_once_per_missing_prefab_class()
    {
        var go = new GameObject("world-emitter-trspawn-test");
        try
        {
            var playback = go.AddComponent<OfficialWorldEmitterPlayback>();
            MethodInfo trySpawn = typeof(OfficialWorldEmitterPlayback).GetMethod(
                "TrySpawn",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(trySpawn);

            const string classX = "we_editmode_trspawn_x_fin1872";
            const string classY = "we_editmode_trspawn_y_fin1872";

            var entryX = new OfficialWorldEmitterTable.Emitter
            {
                map = "EditMode",
                name = "EmitterX",
                prefabClass = classX,
            };
            var entryY = new OfficialWorldEmitterTable.Emitter
            {
                map = "EditMode",
                name = "EmitterY",
                prefabClass = classY,
            };

            LogAssert.Expect(LogType.Error, OfficialWorldEmitterPlayback.FormatMissingPrefabMessage(classX));
            trySpawn.Invoke(playback, new object[] { entryX });
            trySpawn.Invoke(playback, new object[] { entryX });

            LogAssert.Expect(LogType.Error, OfficialWorldEmitterPlayback.FormatMissingPrefabMessage(classY));
            trySpawn.Invoke(playback, new object[] { entryY });

            LogAssert.NoUnexpectedReceived();
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }
}