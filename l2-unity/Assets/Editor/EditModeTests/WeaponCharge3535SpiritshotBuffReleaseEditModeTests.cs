using System;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;

/// <summary>Refs #3535 — spiritshot consume SFX/VFX only on offensive/debuff magic release, not buffs.</summary>
public sealed class WeaponCharge3535SpiritshotBuffReleaseEditModeTests
{
    const int PlayerId = 653_501;
    const int ShieldBuff = 1040;
    const int ConcentrationBuff = 1078;
    const int WindStrike = 1177;
    const int SpiritChargeSkill = 2047;

    int _shotPlays;
    Func<string, AudioClip> _prevLoad;

    [OneTimeSetUp]
    public void BindSkillgrp() => EditModeSkillgrp.Bind();

    [SetUp]
    public void BindShotCounter()
    {
        _shotPlays = 0;
        WeaponChargeSkillPlayback.TestLastImpactSkillId = 0;
        WeaponChargePresentation.TestSpiritMagicConsumeEffectId = 0;
        _prevLoad = InterludeSfxBridge.LoadClip;
        InterludeSfxBridge.LoadClip = path =>
        {
            if (path != null && path.IndexOf("shot", StringComparison.OrdinalIgnoreCase) >= 0)
                _shotPlays++;
            return AudioClip.Create("stub-shot", 441, 1, 44100, false);
        };
    }

    [TearDown]
    public void RestoreLoad() => InterludeSfxBridge.LoadClip = _prevLoad;

    [TestCase(ShieldBuff)]
    [TestCase(ConcentrationBuff)]
    public void Buff_cast_release_with_spirit_charged_no_weapon_charge_shot_sfx(int buffSkillId)
    {
        PlayerEntity hero = PlayerWithSpiritCharge();
        try
        {
            Assert.IsFalse(WeaponChargeSpiritshotConsumeRules.CastConsumesSpiritshotOnRelease(buffSkillId, 1));
            _shotPlays = 0;
            SkillCastSound.PlayReleaseForTests(PlayerId, hero, "", "Throw", "buff-release", buffSkillId, 1);
            Assert.AreEqual(0, _shotPlays, "buff release must not play SkillSoundGrp shot / soul_shot_shot consume");
            Assert.AreEqual(0, WeaponChargeSkillPlayback.TestLastImpactSkillId);
            Assert.IsTrue(hero.IsSpiritshotCharged, "buff must not spend spiritshot charge");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(hero.gameObject);
        }
    }

    [Test]
    public void Offensive_magic_release_with_spirit_charged_plays_consume_once_and_clears_charge()
    {
        PlayerEntity hero = PlayerWithSpiritCharge();
        try
        {
            Assert.IsTrue(WeaponChargeSpiritshotConsumeRules.CastConsumesSpiritshotOnRelease(WindStrike, 1));
            _shotPlays = 0;
            SkillCastSound.PlayReleaseForTests(PlayerId, hero, "", "Throw", "magic-release", WindStrike, 1);
            Assert.AreEqual(1, _shotPlays);
            Assert.AreEqual(SpiritChargeSkill, WeaponChargeSkillPlayback.TestLastImpactSkillId);
            Assert.IsFalse(hero.IsSpiritshotCharged);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(hero.gameObject);
        }
    }

    [Test]
    public void Presentation_consume_direct_call_skips_buff_cast_skill_id()
    {
        PlayerEntity hero = PlayerWithSpiritCharge();
        try
        {
            WeaponChargePresentation.PlaySpiritshotConsumeOnMagicRelease(hero, ShieldBuff, 1);
            Assert.AreEqual(0, WeaponChargePresentation.TestSpiritMagicConsumeEffectId);
            WeaponChargePresentation.PlaySpiritshotConsumeOnMagicRelease(hero, WindStrike, 1);
            Assert.AreEqual(SpiritChargeSkill, WeaponChargePresentation.TestSpiritMagicConsumeEffectId);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(hero.gameObject);
        }
    }

    static PlayerEntity PlayerWithSpiritCharge()
    {
        var go = new GameObject("hero-spirit");
        var hero = go.AddComponent<PlayerEntity>();
        hero.Identity = new EntityIdentity { Id = PlayerId };
        hero.IsSpiritshotCharged = true;
        hero.ActiveWeaponChargeSkillId = SpiritChargeSkill;
        hero.ActiveWeaponChargeShot = WeaponChargeShot.Spiritshot;
        hero.ActiveWeaponChargeUser = ShotUser.Player;
        return hero;
    }
}