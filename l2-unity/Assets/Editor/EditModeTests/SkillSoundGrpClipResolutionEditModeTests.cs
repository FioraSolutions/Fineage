using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Refs #2862: every skillsoundgrp cue with an official wave must load after package-qualified import.
/// </summary>
public sealed class SkillSoundGrpClipResolutionEditModeTests
{
    static readonly HashSet<string> KnownMissingOfficialWaves = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        // gap-report.md: not in any uax catalog; runtime logs package+name.
        "MonSound3:antars_ground_wave",
    };

    Func<string, AudioClip> _previousLoadClip;

    [SetUp]
    public void SetUp()
    {
        OfficialWaveTable.ClearForTests();
        string wavePath = Path.Combine(Application.streamingAssetsPath, OfficialWaveTable.RelativePath);
        Assert.IsTrue(File.Exists(wavePath), "missing " + OfficialWaveTable.RelativePath);
        OfficialWaveTable.LoadFrom(File.ReadAllText(wavePath), wavePath);

        _previousLoadClip = InterludeSfxBridge.LoadClip;
        InterludeSfxBridge.LoadClip = path =>
            string.IsNullOrEmpty(path) ? null : Resources.Load<AudioClip>(path);
    }

    [TearDown]
    public void TearDown()
    {
        InterludeSfxBridge.LoadClip = _previousLoadClip;
        OfficialWaveTable.ClearForTests();
    }

    [Test]
    public void All_skillsoundgrp_cues_with_clip_load_or_are_documented_gap()
    {
        string json = File.ReadAllText(Path.Combine(Application.dataPath, "Resources/Data/SkillSoundGrp.json"));
        var root = JsonUtility.FromJson<GrpRootDto>(json);
        Assert.IsNotNull(root?.entries);

        var failures = new List<string>();
        for (int i = 0; i < root.entries.Length; i++)
        {
            GrpEntryDto row = root.entries[i];
            if (row == null)
                continue;
            CheckCue(row.skillId, "cast", row.castCue, failures);
            CheckCue(row.skillId, "shot", row.shotCue, failures);
            CheckCue(row.skillId, "explode", row.explodeCue, failures);
            CheckCue(row.skillId, "channel", row.channelCue, failures);
        }

        if (failures.Count > 0)
            Assert.Fail("skillsoundgrp cues missing clips:\n" + string.Join("\n", failures));
    }

    static bool IsSkillSoundPackage(string package) =>
        !string.IsNullOrEmpty(package) && package.StartsWith("SkillSound", StringComparison.OrdinalIgnoreCase);

    static void CheckCue(int skillId, string field, GrpCueDto cue, List<string> failures)
    {
        if (cue == null)
            return;
        if (string.IsNullOrEmpty(cue.clip) && string.IsNullOrEmpty(cue.name))
            return;
        if (!IsSkillSoundPackage(cue.package))
            return;

        string key = (cue.package ?? "") + ":" + (cue.name ?? cue.clip ?? "");
        if (KnownMissingOfficialWaves.Contains(key))
            return;

        AudioClip clip = SkillCastSound.EditModeLoadGrpCueClip(cue.package, cue.name, cue.clip, cue.token);
        if (clip == null)
        {
            failures.Add(
                "skillId=" + skillId + " " + field + " package=" + cue.package + " name=" + cue.name + " clip=" + cue.clip);
        }
    }

    [Serializable]
    class GrpRootDto
    {
        public GrpEntryDto[] entries;
    }

    [Serializable]
    class GrpEntryDto
    {
        public int skillId;
        public GrpCueDto castCue;
        public GrpCueDto shotCue;
        public GrpCueDto explodeCue;
        public GrpCueDto channelCue;
    }

    [Serializable]
    class GrpCueDto
    {
        public string package;
        public string name;
        public string clip;
        public string token;
    }
}