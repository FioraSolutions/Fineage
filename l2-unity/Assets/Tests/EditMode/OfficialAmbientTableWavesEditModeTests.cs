using System.Collections.Generic;
using System.IO;
using System;
using System.Text;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Every row in the shipped official ambient table must resolve through OfficialWaveTable.
/// On dev, rows with an empty sound column (pre-fix extraction) fail this fixture.
/// </summary>
public sealed class OfficialAmbientTableWavesEditModeTests
{
    const int MaxReported = 20;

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
    public void Every_official_ambient_actor_resolves_wave()
    {
        string ambientPath = Path.Combine(Application.streamingAssetsPath, OfficialAmbientSoundTable.RelativePath);
        Assert.IsTrue(File.Exists(ambientPath), "missing " + OfficialAmbientSoundTable.RelativePath);
        OfficialAmbientSoundTable.LoadFrom(File.ReadAllBytes(ambientPath), ambientPath);

        string wavePath = Path.Combine(Application.streamingAssetsPath, OfficialWaveTable.RelativePath);
        Assert.IsTrue(File.Exists(wavePath), "missing " + OfficialWaveTable.RelativePath);
        OfficialWaveTable.LoadFrom(File.ReadAllText(wavePath), wavePath);

        IReadOnlyList<OfficialAmbientSoundTable.Entry> rows = OfficialAmbientSoundTable.AllEntries;
        Assert.Greater(rows.Count, 0, "expected rows in official-ambient-objects.tsv.gz");

        var failures = new List<string>();
        int failureCount = 0;
        for (int i = 0; i < rows.Count; i++)
        {
            string failure = TryResolveFailure(rows[i]);
            if (failure == null)
                continue;
            failureCount++;
            if (failures.Count < MaxReported)
                failures.Add(failure);
        }

        if (failureCount > 0)
        {
            var message = new StringBuilder();
            message.Append("official ambient wave resolution failed (total ")
                .Append(failureCount)
                .Append(", showing ")
                .Append(failures.Count)
                .Append("): ");
            for (int i = 0; i < failures.Count; i++)
            {
                if (i > 0)
                    message.Append("; ");
                message.Append(failures[i]);
            }

            Assert.Fail(message.ToString());
        }
    }

    static string TryResolveFailure(OfficialAmbientSoundTable.Entry entry)
    {
        if (string.IsNullOrEmpty(entry.Sound))
            return "map=\"" + entry.Map + "\" name=\"" + entry.Name + "\" empty sound";

        string resourcesPath;
        string error;
        if (entry.Sound.IndexOf('.') >= 0)
        {
            if (OfficialWaveTable.TryResolveDatToken(entry.Sound, out resourcesPath, out error)
                && !string.IsNullOrEmpty(resourcesPath))
                return null;
        }
        else if (OfficialWaveTable.TryResolve(entry.Sound, out OfficialWaveTable.Entry wave, out error)
                 && !string.IsNullOrEmpty(wave.ResourcesPath))
            return null;

        return "map=\"" + entry.Map + "\" name=\"" + entry.Name + "\" sound=\"" + entry.Sound + "\": "
               + (error ?? "missing wave");
    }
}