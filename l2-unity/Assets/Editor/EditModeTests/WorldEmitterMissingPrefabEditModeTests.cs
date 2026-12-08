using NUnit.Framework;

/// <summary>
/// Missing world emitter prefabs are one session error that names the generator command, not one error
/// per prefab class.
/// </summary>
public sealed class WorldEmitterMissingPrefabEditModeTests
{
    [Test]
    public void MissingPrefabMessageNamesTheGeneratorCommand()
    {
        StringAssert.Contains("GenerateWorldMapEmittersCli", OfficialWorldEmitterPlayback.MissingPrefabMessage);
        StringAssert.Contains("Logged once per session", OfficialWorldEmitterPlayback.MissingPrefabMessage);
    }

    [Test]
    public void RepeatedMissingPrefabsLogOnce()
    {
        var go = new UnityEngine.GameObject("world-emitter-playback-test");
        try
        {
            OfficialWorldEmitterPlayback.ResetMissingPrefabLogForTests();
            var playback = go.AddComponent<OfficialWorldEmitterPlayback>();
            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Error,
                OfficialWorldEmitterPlayback.MissingPrefabMessage);
            var note = typeof(OfficialWorldEmitterPlayback).GetMethod("NoteMissingPrefab",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(note);
            note.Invoke(playback, null);
            note.Invoke(playback, null);
            note.Invoke(playback, null);
            UnityEngine.TestTools.LogAssert.NoUnexpectedReceived();
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }
}
