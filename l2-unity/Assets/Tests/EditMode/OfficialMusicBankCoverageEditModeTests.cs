using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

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
    public void Orc_village_T14_F_resolves_to_Music_bank_event()
    {
        OfficialMusicBankEvents.LoadFrom(
            File.ReadAllText(Path.Combine(Application.streamingAssetsPath, OfficialMusicBankEvents.RelativePath)),
            "prod://bank");
        Assert.IsTrue(OfficialMusicVolumeBankCoverage.TryGetOrcVillageT14F(out string path), "T14_F must map to a Music.bank event");
        StringAssert.StartsWith("event:/Music/", path);
        StringAssert.Contains("t14_f", path.ToLowerInvariant());
    }

    [Test]
    public void Every_music_volume_track_resolves_in_official_music_bank_events()
    {
        IReadOnlyList<string> missing = OfficialMusicVolumeBankCoverage.CollectUnresolvedMusicVolumeTracks();
        if (missing.Count == 0)
            return;
        Assert.Fail(
            "MusicVolume tracks missing from Music.bank mapping (" + missing.Count + "): "
            + string.Join(", ", missing));
    }
}