using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Refs #2728: Dion town BGM (NT_Dion / MusicVolume6) and Floran village horse/dog ambient pacing.
/// </summary>
public sealed class DionTownAudio2728EditModeTests
{
    const string DionMap = "20_22";
    const int DionTownMusicId = 202201;
    const string DionTrack = "NT_Dion";

    [SetUp]
    public void SetUp()
    {
        OfficialMusicInfo.ClearForTests();
        OfficialMusicBankEvents.ClearForTests();
        OfficialMusicVolumeTable.ClearForTests();
        OfficialAmbientSoundTable.ClearForTests();
    }

    [TearDown]
    public void TearDown()
    {
        OfficialMusicInfo.ClearForTests();
        OfficialMusicBankEvents.ClearForTests();
        OfficialMusicVolumeTable.ClearForTests();
        OfficialAmbientSoundTable.ClearForTests();
    }

    [Test]
    public void Dion_town_center_matches_MusicVolume6_and_NT_Dion_track()
    {
        OfficialMusicVolumeTable.Load();
        Assert.IsTrue(OfficialMusicVolumeTable.HasVolumes);

        var dionCenter = new Vector3(18748f, 145437f, -3132f);
        VectorUtils.GetSwMapTile(dionCenter, out int tileX, out int tileY);
        OfficialMusicVolumeTable.Volume vol = OfficialMusicVolumeTable.FindContainingNearby(dionCenter, tileX, tileY, DionMap);
        Assert.IsNotNull(vol, "Dion town center must be inside an official MusicVolume");
        Assert.AreEqual(DionMap, vol.map);
        Assert.AreEqual("MusicVolume6", vol.name);
        Assert.AreEqual(DionTownMusicId, vol.musicId);

        string infoPath = Path.Combine(Application.streamingAssetsPath, OfficialMusicInfo.RelativePath);
        OfficialMusicInfo.LoadFrom(File.ReadAllText(infoPath), infoPath);
        Assert.AreEqual(DionTrack, OfficialMusicInfo.TracksFor(DionTownMusicId)[0]);
    }

    [Test]
    public void Dion_NT_Dion_resolves_via_ogg_stream_when_retail_file_present_and_fails_without_asset()
    {
        OfficialMusicInfo.LoadFrom("id\tcnt\ttrack\n" + DionTownMusicId + "\t1\t" + DionTrack + "\n", "test://musicinfo");
        OfficialMusicBankEvents.LoadFrom("track\tevent_path\n", "test://bank-empty");

        string tempDir = Path.Combine(Path.GetTempPath(), "fineage-dion-music-" + System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var vol = new OfficialMusicVolumeTable.Volume
            {
                map = DionMap,
                name = "MusicVolume6",
                musicId = DionTownMusicId
            };

            var noAsset = new[] { tempDir };
            OfficialMusicResolution missing = OfficialMusicVolumeResolver.Resolve(vol, isNight: false, oggRoots: noAsset);
            Assert.IsFalse(missing.Resolved);
            StringAssert.Contains(DionTrack, missing.Error);
            StringAssert.Contains(DionMap, missing.Error);

            string dionOgg = Path.Combine(tempDir, "nt_dion.ogg");
            File.WriteAllBytes(dionOgg, new byte[] { (byte)'O', (byte)'g', (byte)'g', (byte)'S', 0, 0 });

            OfficialMusicResolution resolved = OfficialMusicVolumeResolver.Resolve(vol, isNight: false, oggRoots: noAsset);
            Assert.IsTrue(resolved.Resolved);
            Assert.AreEqual(OfficialMusicSourceKind.OggStreamFile, resolved.Kind);
            Assert.AreEqual(dionOgg, resolved.Target);
            Assert.AreEqual(DionTrack, resolved.Track);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Test]
    public void Dion_horse_and_dog_ambients_are_random_one_shots_not_continuous_loops()
    {
        string ambientPath = Path.Combine(Application.streamingAssetsPath, OfficialAmbientSoundTable.RelativePath);
        Assert.IsTrue(File.Exists(ambientPath), ambientPath);
        OfficialAmbientSoundTable.LoadFrom(File.ReadAllBytes(ambientPath), ambientPath);

        OfficialAmbientSoundTable.Entry horse = Find(DionMap, "fv_horse_01");
        OfficialAmbientSoundTable.Entry dog = Find(DionMap, "fv_dog_01");
        Assert.AreEqual(30, horse.Random);
        Assert.AreEqual(30, dog.Random);
        Assert.AreEqual(AmbientSoundType.AST1_Day, horse.Type);
        Assert.AreEqual(AmbientSoundType.AST1_Day, dog.Type);
        Assert.IsFalse(OfficialAmbientSoundUnits.IsContinuousClipLoop(horse.Random));
        Assert.IsFalse(OfficialAmbientSoundUnits.IsContinuousClipLoop(dog.Random));
    }

    [Test]
    public void Random_ambient_one_shot_cycle_includes_retrigger_delay_after_clip_length()
    {
        const float clipSeconds = 2.5f;
        float cycle = OfficialAmbientSoundUnits.ComputeRandomOneShotCycleSeconds(clipSeconds);
        float expected = clipSeconds * OfficialAmbientSoundUnits.OneShotClipLengthMargin
            + OfficialAmbientSoundUnits.RandomRetriggerDelaySeconds;
        Assert.AreEqual(expected, cycle, 0.0001f);
        Assert.Greater(cycle, clipSeconds, "Interlude random ambients pause between attempts, not clip-length-only");
    }

    static OfficialAmbientSoundTable.Entry Find(string map, string soundSuffix)
    {
        var rows = OfficialAmbientSoundTable.ForMap(map);
        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i].Sound.EndsWith(soundSuffix, System.StringComparison.Ordinal))
                return rows[i];
        }

        Assert.Fail("missing ambient map=\"" + map + "\" sound=\"*" + soundSuffix + "\"");
        return default;
    }
}