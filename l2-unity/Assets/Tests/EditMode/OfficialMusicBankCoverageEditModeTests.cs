using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// EditMode contract matches pr-sanity <c>build_official_music_bank_events.py --check</c>:
/// every committed TSV row must resolve in Music.bank at runtime.
/// Full MusicVolume coverage is audited separately via the same script's <c>--audit</c> (#2537).
/// </summary>
public sealed class OfficialMusicBankCoverageEditModeTests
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
    public void Committed_official_music_bank_event_rows_resolve_in_Music_bank()
    {
        string path = Path.Combine(Application.streamingAssetsPath, OfficialMusicBankEvents.RelativePath);
        Assert.IsTrue(File.Exists(path), path);
        string text = File.ReadAllText(path);
        using var reader = new StringReader(text);
        Assert.AreEqual("track\tevent_path", reader.ReadLine());
        string line;
        int count = 0;
        while ((line = reader.ReadLine()) != null)
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;
            string[] cols = line.Split('\t');
            Assert.AreEqual(2, cols.Length, line);
            string track = cols[0];
            string expectedPath = cols[1];
            Assert.IsTrue(
                OfficialMusicBankEvents.TryResolve(track, out string actual, out string err),
                track + ": " + err);
            Assert.AreEqual(expectedPath, actual, track);
            count++;
        }

        Assert.Greater(count, 0, "official-music-bank-events.tsv must list at least one mapped track");
    }
}