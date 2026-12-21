using System.Text;
using NUnit.Framework;
using UnityEngine;

public class OfficialMusicVolumeEditModeTests
{
    [SetUp]
    public void SetUp()
    {
        OfficialMusicInfo.ClearForTests();
        OfficialMusicBankEvents.ClearForTests();
        OfficialMusicVolumeTable.ClearForTests();
    }

    [TearDown]
    public void TearDown()
    {
        OfficialMusicInfo.ClearForTests();
        OfficialMusicBankEvents.ClearForTests();
        OfficialMusicVolumeTable.ClearForTests();
    }

    [Test]
    public void Musicinfo_and_bank_resolve_official_speaking_track()
    {
        OfficialMusicInfo.LoadFrom("id\tcnt\ttrack\n172501\t1\tNT_Speaking\n", "test://musicinfo");
        OfficialMusicBankEvents.LoadFrom(
            "track\tevent_path\nNT_Speaking\tevent:/Music/l2_lobby/nt_speaking\n",
            "test://bank");
        Assert.AreEqual("NT_Speaking", OfficialMusicInfo.TracksFor(172501)[0]);
        Assert.IsTrue(OfficialMusicBankEvents.TryResolve("NT_Speaking", out string path, out _));
        Assert.AreEqual("event:/Music/l2_lobby/nt_speaking", path);
        Assert.IsFalse(OfficialMusicBankEvents.TryResolve("F07_F", out _, out string error));
        Assert.IsTrue(error.Contains("track=\"F07_F\""), error);
    }

    [Test]
    public void Point_in_official_brush_uses_world_space_polys()
    {
        var verts = new[]
        {
            new Vector3(0, 0, 0),
            new Vector3(10, 0, 0),
            new Vector3(10, 10, 0),
            new Vector3(0, 10, 0)
        };
        // six axis-aligned box faces would be better; use a unit cube via two tests of AABB+planes
        var polys = new[]
        {
            new OfficialBrushSolid.Poly(Vector3.back, verts),
            new OfficialBrushSolid.Poly(Vector3.forward, new[]
            {
                new Vector3(0, 0, 10), new Vector3(0, 10, 10), new Vector3(10, 10, 10), new Vector3(10, 0, 10)
            }),
            new OfficialBrushSolid.Poly(Vector3.left, new[]
            {
                new Vector3(0, 0, 0), new Vector3(0, 0, 10), new Vector3(0, 10, 10), new Vector3(0, 10, 0)
            }),
            new OfficialBrushSolid.Poly(Vector3.right, new[]
            {
                new Vector3(10, 0, 0), new Vector3(10, 10, 0), new Vector3(10, 10, 10), new Vector3(10, 0, 10)
            }),
            new OfficialBrushSolid.Poly(Vector3.down, new[]
            {
                new Vector3(0, 0, 0), new Vector3(10, 0, 0), new Vector3(10, 0, 10), new Vector3(0, 0, 10)
            }),
            new OfficialBrushSolid.Poly(Vector3.up, new[]
            {
                new Vector3(0, 10, 0), new Vector3(0, 10, 10), new Vector3(10, 10, 10), new Vector3(10, 10, 0)
            })
        };
        var min = new Vector3(0, 0, 0);
        var max = new Vector3(10, 10, 10);
        Assert.IsTrue(OfficialBrushSolid.Contains(new Vector3(5, 5, 5), min, max, polys));
        Assert.IsFalse(OfficialBrushSolid.Contains(new Vector3(15, 5, 5), min, max, polys));
        Assert.IsFalse(OfficialBrushSolid.Contains(new Vector3(-1, 5, 5), min, max, polys));
    }

    [Test]
    public void Fmod_guard_rejects_non_null_path_with_zero_guid()
    {
        // In Unity Editor, EventReference.IsNull is false when Path is non-empty even if Guid is zero.
        Assert.IsFalse(OfficialMusicFmodGuard.IsEventReferenceUsable(eventReferenceIsNull: false, guidIsNull: true));
        Assert.IsFalse(OfficialMusicFmodGuard.IsResolved(eventReferenceIsNull: false, guidIsNull: true, studioEventAvailable: true));
        Assert.IsFalse(OfficialMusicFmodGuard.IsResolved(eventReferenceIsNull: false, guidIsNull: false, studioEventAvailable: false));
        Assert.IsTrue(OfficialMusicFmodGuard.IsResolved(eventReferenceIsNull: false, guidIsNull: false, studioEventAvailable: true));
    }

    [Test]
    public void Playback_tracker_does_not_retry_failed_event_every_tick_in_same_volume()
    {
        var tracker = new OfficialMusicPlaybackTracker();
        int attempts = 0;

        for (int tick = 0; tick < 5; tick++)
        {
            bool started = tracker.TryTransition("17_25:MusicVolume_Shop", "event:/Music/Interior/s16_l", _ =>
            {
                attempts++;
                return false;
            });
            Assert.IsFalse(started);
        }

        Assert.AreEqual(1, attempts, "Missing/failed FMOD event must not retry every tick inside the same volume");

        bool moved = tracker.TryTransition("17_25:MusicVolume_Town", "event:/Music/17_25/17_25_talkingisland", _ =>
        {
            attempts++;
            return true;
        });
        Assert.IsTrue(moved);
        Assert.AreEqual(2, attempts);

        Assert.IsTrue(tracker.Reset());
        Assert.IsFalse(tracker.Reset());
        tracker.TryTransition("17_25:MusicVolume_Shop", "event:/Music/Interior/s16_l", _ =>
        {
            attempts++;
            return false;
        });
        Assert.AreEqual(3, attempts);
    }

    [Test]
    public void Missing_town_music_error_throttle_emits_once_per_event_path()
    {
        AudioErrorThrottle.ClearForTests();
        const string key = "town-missing:event:/Music/Interior/s16_l";
        Assert.IsTrue(AudioErrorThrottle.TryEmit(key, 1f, once: true, out _));
        Assert.IsFalse(AudioErrorThrottle.TryEmit(key, 2f, once: true, out _));
        Assert.IsFalse(AudioErrorThrottle.TryEmit(key, 100f, once: true, out _));
        AudioErrorThrottle.ClearForTests();
    }
}
