using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Refs #1869: every shipped official MusicVolume nMusicID must resolve through musicinfo-tracks.tsv.
/// </summary>
public sealed class OfficialMusicVolumeMusicinfoEditModeTests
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
    public void Every_official_music_volume_nMusicID_has_musicinfo_tracks()
    {
        OfficialMusicVolumeTable.Load();
        Assert.IsTrue(OfficialMusicVolumeTable.HasVolumes);

        string infoPath = Path.Combine(Application.streamingAssetsPath, OfficialMusicInfo.RelativePath);
        Assert.IsTrue(File.Exists(infoPath), infoPath);
        OfficialMusicInfo.LoadFrom(File.ReadAllText(infoPath), infoPath);

        var missingIds = new List<int>();
        IReadOnlyList<OfficialMusicVolumeTable.Volume> volumes = OfficialMusicVolumeTable.AllEntries;
        for (int i = 0; i < volumes.Count; i++)
        {
            CollectMissing(volumes[i].musicId, missingIds);
            if (volumes[i].hasNightMusic && volumes[i].nightMusicId != 0)
                CollectMissing(volumes[i].nightMusicId, missingIds);
        }

        Assert.IsEmpty(
            missingIds,
            "musicinfo-tracks.tsv must define every nMusicID used by official-music-volumes.json.gz; missing ids: "
                + string.Join(", ", missingIds));
    }

    [Test]
    public void Major_NT_town_tracks_are_named_in_musicinfo_for_volume_ids()
    {
        OfficialMusicVolumeTable.Load();
        string infoPath = Path.Combine(Application.streamingAssetsPath, OfficialMusicInfo.RelativePath);
        OfficialMusicInfo.LoadFrom(File.ReadAllText(infoPath), infoPath);

        var checks = new (int musicId, string track)[]
        {
            (192101, "NT_Gludio"),
            (211901, "NT_Elf"),
            (222201, "NT_Giran"),
            (202201, "NT_Dion"),
            (181402, "NT_Orc"),
        };

        for (int i = 0; i < checks.Length; i++)
        {
            IReadOnlyList<string> tracks = OfficialMusicInfo.TracksFor(checks[i].musicId);
            Assert.IsTrue(tracks.Count > 0, "musicinfo missing id " + checks[i].musicId);
            Assert.AreEqual(checks[i].track, tracks[0], "nMusicID=" + checks[i].musicId);
        }
    }

    static void CollectMissing(int musicId, List<int> missingIds)
    {
        if (musicId == 0)
            return;
        IReadOnlyList<string> tracks = OfficialMusicInfo.TracksFor(musicId);
        if (tracks.Count > 0)
            return;
        if (!missingIds.Contains(musicId))
            missingIds.Add(musicId);
    }
}