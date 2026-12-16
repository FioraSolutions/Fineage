using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2368: playable ambient actors on 20_18 must carry a resolved official wave.
/// Actors with class-default None (no AmbientSound in the Interlude dump) are not playable
/// and must not appear in official-ambient-objects.tsv.gz.
/// </summary>
public sealed class Tile20_18AmbientWavesEditModeTests
{
    const string Tile = "20_18";
    const string SilentActor = "AmbientSoundObject347";

    [SetUp]
    public void SetUp()
    {
        OfficialAmbientSoundTable.ClearForTests();
        OfficialWaveTable.ClearForTests();
    }

    [TearDown]
    public void TearDown()
    {
        OfficialAmbientSoundTable.ClearForTests();
        OfficialWaveTable.ClearForTests();
    }

    [Test]
    public void Tile_20_18_every_official_ambient_actor_resolves_wave()
    {
        string ambientPath = Path.Combine(Application.streamingAssetsPath, OfficialAmbientSoundTable.RelativePath);
        Assert.IsTrue(File.Exists(ambientPath), "missing " + OfficialAmbientSoundTable.RelativePath);
        OfficialAmbientSoundTable.LoadFrom(File.ReadAllBytes(ambientPath), ambientPath);

        string wavePath = Path.Combine(Application.streamingAssetsPath, OfficialWaveTable.RelativePath);
        Assert.IsTrue(File.Exists(wavePath), "missing " + OfficialWaveTable.RelativePath);
        OfficialWaveTable.LoadFrom(File.ReadAllText(wavePath), wavePath);

        IReadOnlyList<OfficialAmbientSoundTable.Entry> rows = OfficialAmbientSoundTable.ForMap(Tile);
        Assert.Greater(rows.Count, 0, "expected ambient actors on " + Tile);

        for (int i = 0; i < rows.Count; i++)
        {
            OfficialAmbientSoundTable.Entry entry = rows[i];
            Assert.AreNotEqual(SilentActor, entry.Name,
                "Interlude " + Tile + " " + SilentActor + " has no AmbientSound property in the official dump; "
                + "it must not be in official-ambient-objects.tsv.gz.");
            Assert.IsTrue(OfficialAmbientSoundTable.PlacesSound(entry.Sound),
                "map=\"" + entry.Map + "\" name=\"" + entry.Name + "\" has empty sound");
            AssertWaveResolves(entry);
        }
    }

    static void AssertWaveResolves(OfficialAmbientSoundTable.Entry entry)
    {
        string resourcesPath;
        string error;
        if (entry.Sound.IndexOf('.') >= 0)
        {
            Assert.IsTrue(
                OfficialWaveTable.TryResolveDatToken(entry.Sound, out resourcesPath, out error),
                "ambient actor map=\"" + entry.Map + "\" name=\"" + entry.Name + "\" sound=\"" + entry.Sound + "\": "
                + (error ?? "missing wave"));
        }
        else
        {
            Assert.IsTrue(
                OfficialWaveTable.TryResolve(entry.Sound, out OfficialWaveTable.Entry wave, out error),
                "ambient actor map=\"" + entry.Map + "\" name=\"" + entry.Name + "\" sound=\"" + entry.Sound + "\": "
                + (error ?? "missing wave"));
            resourcesPath = wave.ResourcesPath;
        }

        Assert.IsFalse(string.IsNullOrEmpty(resourcesPath),
            "ambient actor map=\"" + entry.Map + "\" name=\"" + entry.Name + "\" resolved empty Resources path");
    }
}