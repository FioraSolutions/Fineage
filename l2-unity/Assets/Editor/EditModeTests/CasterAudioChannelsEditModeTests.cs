using NUnit.Framework;
using UnityEngine;

public sealed class CasterAudioChannelsEditModeTests
{
    [Test]
    public void Pool_keeps_hero_and_evicts_farthest_non_hero_when_full()
    {
        var camGo = new GameObject("MainCamera");
        camGo.tag = "MainCamera";
        camGo.AddComponent<Camera>();
        var root = new GameObject("caster-audio-root").transform;
        try
        {
            var pool = new CasterAudioChannels(root);
            var heroClip = AudioClip.Create("hero_cast", 800, 1, 8000, false);
            var farClip = AudioClip.Create("far_cast", 800, 1, 8000, false);

            for (int i = 1; i <= CasterAudioChannels.MaxActiveCasters; i++)
                pool.PlayCast(i, new Vector3(i * 0.8f, 0f, 0f), isHero: false, farClip, 1f, 1f);

            pool.PlayCast(9999, Vector3.zero, isHero: true, heroClip, 1f, 1f);
            Assert.IsTrue(pool.IsCastPlaying(9999), "hero channel must not be evicted");

            pool.PlayCast(CasterAudioChannels.MaxActiveCasters + 5, new Vector3(1f, 0f, 0f), isHero: false, farClip, 1f, 1f);
            Assert.IsFalse(pool.IsCastPlaying(CasterAudioChannels.MaxActiveCasters),
                "farthest non-hero slot should be evicted for a nearer caster");
        }
        finally
        {
            Object.DestroyImmediate(root.gameObject);
            Object.DestroyImmediate(camGo);
        }
    }

    [Test]
    public void StopAll_destroys_caster_audio_child_objects()
    {
        var root = new GameObject("caster-audio-stop-all").transform;
        try
        {
            var pool = new CasterAudioChannels(root);
            var clip = AudioClip.Create("cast", 800, 1, 8000, false);
            pool.PlayCast(5, Vector3.zero, true, clip, 1f, 1f);
            Assert.AreEqual(2, root.childCount, "cast + voice children per caster");

            pool.StopAll();
            Assert.AreEqual(0, root.childCount, "StopAll must destroy AudioSource GameObjects");
        }
        finally
        {
            Object.DestroyImmediate(root.gameObject);
        }
    }

    [Test]
    public void Stop_cast_only_touches_requested_caster()
    {
        var camGo = new GameObject("MainCamera");
        camGo.tag = "MainCamera";
        camGo.AddComponent<Camera>();
        var root = new GameObject("caster-audio-stop").transform;
        try
        {
            var pool = new CasterAudioChannels(root);
            var clip = AudioClip.Create("cast", 800, 1, 8000, false);
            pool.PlayCast(10, Vector3.zero, true, clip, 1f, 1f);
            pool.PlayCast(20, Vector3.zero, false, clip, 1f, 1f);
            pool.StopCast(10);
            Assert.IsFalse(pool.IsCastPlaying(10));
            Assert.IsTrue(pool.IsCastPlaying(20));
        }
        finally
        {
            Object.DestroyImmediate(root.gameObject);
            Object.DestroyImmediate(camGo);
        }
    }
}