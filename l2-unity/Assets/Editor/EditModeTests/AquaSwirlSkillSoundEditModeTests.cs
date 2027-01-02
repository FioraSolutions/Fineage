using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Refs #2862: skill 1175 must resolve SkillSound4 package clips (not flat skillsound/uax ice-alias).
/// </summary>
public sealed class AquaSwirlSkillSoundEditModeTests
{
    const int AquaSwirlSkillId = 1175;
    const string GrpResource = "Data/SkillSoundGrp";
    const string Skillsound4CastPath = "Data/Sounds/SkillSound/skillsound4/aqua_swirl_cast";
    const string Skillsound4ShotPath = "Data/Sounds/SkillSound/skillsound4/aqua_swirl_shot";
    const string FlatExplosionPath = "Data/Sounds/SkillSound/aqua_swirl_explosion";
    const string FlatCastStemPath = "Data/Sounds/SkillSound/aqua_swirl_cast";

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

    static GrpCueDto LoadSkill1175ExplodeCue()
    {
        TextAsset asset = Resources.Load<TextAsset>(GrpResource);
        Assert.IsNotNull(asset, GrpResource);
        GrpRoot root = JsonUtility.FromJson<GrpRoot>(asset.text);
        Assert.IsNotNull(root?.entries);
        for (int i = 0; i < root.entries.Length; i++)
        {
            GrpEntry e = root.entries[i];
            if (e != null && e.skillId == AquaSwirlSkillId)
                return e.explodeCue;
        }

        Assert.Fail("no skillsoundgrp row for skill " + AquaSwirlSkillId);
        return null;
    }

    [Test]
    public void Skill1175_cast_and_shot_resolve_to_skillsound4_package_paths()
    {
        Assert.IsTrue(
            SkillCastSound.TryResolveEffectClip("SkillSound4", "aqua_swirl_cast", "aqua_swirl_cast", out string castPath, out string castErr),
            castErr);
        Assert.IsTrue(
            SkillCastSound.TryResolveEffectClip("SkillSound4", "aqua_swirl_shot", "aqua_swirl_shot", out string shotPath, out string shotErr),
            shotErr);

        Assert.AreEqual(Skillsound4CastPath, castPath);
        Assert.AreEqual(Skillsound4ShotPath, shotPath);
        StringAssert.DoesNotContain("/skillsound/aqua_swirl", castPath);
        StringAssert.DoesNotContain("/skillsound/aqua_swirl", shotPath);
        Assert.AreNotEqual(FlatCastStemPath, castPath);
    }

    [Test]
    public void Skill1175_explosion_resolves_to_unique_skillsound4_flat_path()
    {
        GrpCueDto explode = LoadSkill1175ExplodeCue();
        Assert.IsNotNull(explode);
        Assert.IsTrue(
            SkillCastSound.TryResolveEffectClip(explode.package, explode.name, explode.clip, out string path, out string err),
            err);
        Assert.AreEqual(FlatExplosionPath, path);
        Assert.IsNotNull(Resources.Load<AudioClip>(FlatExplosionPath), "missing Resources/" + FlatExplosionPath);
    }

    [Test]
    public void Packaged_cast_logs_missing_instead_of_flat_ice_alias_stem()
    {
        bool hasPackageClip = Resources.Load<AudioClip>(Skillsound4CastPath) != null;
        if (hasPackageClip)
        {
            Assert.IsFalse(SkillCastSound.EditModeCastSfxWouldLogMissingClip(AquaSwirlSkillId));
            return;
        }

        LogAssert.Expect(LogType.Error, new Regex("\\[SkillCastSound\\] missing clip at official path=.*skillsound4/aqua_swirl_cast"));
        Assert.IsTrue(
            SkillCastSound.EditModeCastSfxWouldLogMissingClip(AquaSwirlSkillId),
            "SkillSound4 cast must not silently fall back to flat stem when package clip is absent");
    }

    [Test]
    public void Explode_clip_loads_from_official_resolve_path()
    {
        GrpCueDto explode = LoadSkill1175ExplodeCue();
        Assert.IsTrue(
            SkillCastSound.TryResolveEffectClip(explode.package, explode.name, explode.clip, out string path, out _));
        Assert.IsNotNull(Resources.Load<AudioClip>(path), "Resources/" + path);
        Assert.IsNotNull(InterludeSfx.Load(path), "InterludeSfx.Load(" + path + ")");
    }

    [Serializable]
    class GrpRoot
    {
        public GrpEntry[] entries;
    }

    [Serializable]
    class GrpEntry
    {
        public int skillId;
        public GrpCueDto explodeCue;
    }

    [Serializable]
    class GrpCueDto
    {
        public string package;
        public string name;
        public string clip;
        public float rad;
    }
}