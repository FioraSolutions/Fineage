using System.Collections.Generic;
using System.IO;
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

    [Test]
    public void All_major_interlude_towns_match_official_music_volumes_and_tracks()
    {
        OfficialMusicVolumeTable.Load();
        Assert.IsTrue(OfficialMusicVolumeTable.HasVolumes, "official-music-volumes.json.gz must load");

        var towns = new (string name, Vector3 ue, string expectedMap, int expectedMusicId, string expectedTrack)[]
        {
            ("Talking Island", new Vector3(-84318f, 244579f, -3730f), "17_25", 172501, "NT_Speaking"),
            ("Elven Village", new Vector3(46934f, 51467f, -2977f), "21_19", 211901, "NT_Elf"),
            ("Dark Elven Village", new Vector3(9745f, 15606f, -4574f), "20_18", 201801, "NT_DarkElf"),
            ("Orc Village", new Vector3(-44836f, -112524f, -235f), "18_14", 181402, "NT_Orc"),
            ("Dwarven Village", new Vector3(115113f, -178212f, -901f), "23_12", 231201, "NT_Dwarf"),
            ("Gludin", new Vector3(-80826f, 149775f, -3043f), "17_22", 172201, "NT_Gludin"),
            ("Gludio", new Vector3(-12672f, 122776f, -3116f), "19_21", 192101, "NT_Gludio"),
            ("Dion", new Vector3(18748f, 145437f, -3132f), "20_22", 202201, "NT_Dion"),
            ("Floran", new Vector3(17430f, 170103f, -3496f), "20_23", 202301, "NT_Floren"),
            ("Giran", new Vector3(83400f, 147943f, -3404f), "22_22", 222201, "NT_Giran"),
            ("Heine", new Vector3(111409f, 219364f, -3545f), "23_24", 232409, "NT_Heiness"),
            ("Oren", new Vector3(82956f, 53162f, -1495f), "22_19", 221902, "NT_Oren"),
            ("Hunters Village", new Vector3(117110f, 76883f, -2695f), "23_20", 232001, "NT_Hunters"),
            ("Aden", new Vector3(146331f, 25762f, -2018f), "24_18", 241801, "NT_Aden"),
            ("Goddard", new Vector3(147928f, -55273f, -2734f), "24_16", 241603, "T10_F"),
            ("Rune", new Vector3(43799f, -47727f, -798f), "21_16", 211603, "T14_S01"),
            ("Schuttgart", new Vector3(87386f, -143246f, -1293f), "22_13", 221311, "T10_F"),
        };

        for (int i = 0; i < towns.Length; i++)
        {
            var t = towns[i];
            VectorUtils.GetSwMapTile(t.ue, out int tileX, out int tileY);
            OfficialMusicVolumeTable.Volume vol = OfficialMusicVolumeTable.FindContainingNearby(t.ue, tileX, tileY, null);
            Assert.IsNotNull(vol, t.name + " must match an official MusicVolume");
            Assert.AreEqual(t.expectedMap, vol.map, t.name + " map mismatch");
            Assert.AreEqual(t.expectedMusicId, vol.musicId, t.name + " nMusicID mismatch");
            IReadOnlyList<string> tracks = OfficialMusicInfo.TracksFor(vol.musicId);
            Assert.IsTrue(tracks.Count > 0, t.name + " musicinfo must have tracks");
            Assert.AreEqual(t.expectedTrack, tracks[0], t.name + " primary track mismatch");
        }
    }

    [Test]
    public void Resolver_uses_bank_first_then_ogg_stream_and_fails_loudly_when_missing()
    {
        OfficialMusicInfo.LoadFrom(
            "id\tcnt\ttrack\n"
            + "172501\t1\tNT_Speaking\n"
            + "222201\t1\tNT_Giran\n"
            + "192101\t1\tNT_Gludio\n"
            + "202201\t1\tNT_Dion\n",
            "test://musicinfo");
        OfficialMusicBankEvents.LoadFrom(
            "track\tevent_path\n"
            + "NT_Speaking\tevent:/Music/17_25/17_25_talkingisland\n",
            "test://bank");

        string tempDir = Path.Combine(Path.GetTempPath(), "fineage-music-test-" + System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            string giranOgg = Path.Combine(tempDir, "nt_giran.ogg");
            File.WriteAllBytes(giranOgg, new byte[] { (byte)'O', (byte)'g', (byte)'g', (byte)'S', 0, 0 });

            string gludioL2sd = Path.Combine(tempDir, "nt_gludio.ogg");
            File.WriteAllBytes(gludioL2sd, new byte[] { (byte)'L', (byte)'2', (byte)'S', (byte)'D', 0, 0 });

            var roots = new[] { tempDir };

            var tiVol = new OfficialMusicVolumeTable.Volume { map = "17_25", name = "MusicVolume9", musicId = 172501 };
            OfficialMusicResolution tiRes = OfficialMusicVolumeResolver.Resolve(tiVol, isNight: false, oggRoots: roots);
            Assert.IsTrue(tiRes.Resolved);
            Assert.AreEqual(OfficialMusicSourceKind.FmodBankEvent, tiRes.Kind);
            Assert.AreEqual("event:/Music/17_25/17_25_talkingisland", tiRes.Target);

            var giranVol = new OfficialMusicVolumeTable.Volume { map = "22_22", name = "MusicVolume4", musicId = 222201 };
            OfficialMusicResolution giranRes = OfficialMusicVolumeResolver.Resolve(giranVol, isNight: false, oggRoots: roots);
            Assert.IsTrue(giranRes.Resolved);
            Assert.AreEqual(OfficialMusicSourceKind.OggStreamFile, giranRes.Kind);
            Assert.AreEqual(giranOgg, giranRes.Target);

            var gludioVol = new OfficialMusicVolumeTable.Volume { map = "19_21", name = "MusicVolume16", musicId = 192101 };
            OfficialMusicResolution gludioRes = OfficialMusicVolumeResolver.Resolve(gludioVol, isNight: false, oggRoots: roots);
            Assert.IsFalse(gludioRes.Resolved);
            Assert.IsTrue(gludioRes.Error.Contains("L2SD") && gludioRes.Error.Contains("NT_Gludio"), gludioRes.Error);

            var dionVol = new OfficialMusicVolumeTable.Volume { map = "20_22", name = "MusicVolume6", musicId = 202201 };
            OfficialMusicResolution dionRes = OfficialMusicVolumeResolver.Resolve(dionVol, isNight: false, oggRoots: roots);
            Assert.IsFalse(dionRes.Resolved);
            Assert.IsTrue(
                dionRes.Error.Contains("202201")
                && dionRes.Error.Contains("20_22")
                && dionRes.Error.Contains("NT_Dion"),
                dionRes.Error);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Test]
    public void Teleport_and_zone_transitions_switch_and_stop_town_music_cleanly()
    {
        var tracker = new OfficialMusicPlaybackTracker();
        var played = new List<string>();

        Assert.IsTrue(tracker.TryTransition("17_25/MusicVolume9", "event:/Music/17_25/17_25_talkingisland", p =>
        {
            played.Add(p);
            return true;
        }));
        Assert.IsFalse(tracker.TryTransition("17_25/MusicVolume9", "event:/Music/17_25/17_25_talkingisland", p =>
        {
            played.Add(p);
            return true;
        }));

        // Teleport to Oren
        Assert.IsTrue(tracker.TryTransition("22_19/MusicVolume9", "event:/Music/l2_lobby/nt_oren", p =>
        {
            played.Add(p);
            return true;
        }));

        // Leave town into wilderness (or missing-track town) -> Reset stops old theme
        Assert.IsTrue(tracker.Reset());
        Assert.IsFalse(tracker.Reset());

        // Teleport back into Talking Island -> restarts cleanly
        Assert.IsTrue(tracker.TryTransition("17_25/MusicVolume9", "event:/Music/17_25/17_25_talkingisland", p =>
        {
            played.Add(p);
            return true;
        }));

        Assert.AreEqual(3, played.Count);
        Assert.AreEqual("event:/Music/17_25/17_25_talkingisland", played[0]);
        Assert.AreEqual("event:/Music/l2_lobby/nt_oren", played[1]);
        Assert.AreEqual("event:/Music/17_25/17_25_talkingisland", played[2]);
    }
}
