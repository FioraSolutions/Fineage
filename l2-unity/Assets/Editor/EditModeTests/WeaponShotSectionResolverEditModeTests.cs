using NUnit.Framework;

public sealed class WeaponShotSectionResolverEditModeTests
{
    [Test]
    public void Bare_hands_types_return_HAND()
    {
        Assert.AreEqual(
            "HAND",
            WeaponShotSectionResolver.Resolve(
                CombatStyleProfile.BareHand,
                WeaponType.none,
                WeaponType.none));
    }

    [Test]
    public void Ranged_combat_style_returns_BOW()
    {
        CombatStyleProfile bow = CombatStyleProfileResolver.Resolve(
            new Weapongrp { WeaponType = WeaponType.bow },
            weaponItemId: 14);
        Assert.AreEqual(
            "BOW",
            WeaponShotSectionResolver.Resolve(bow, WeaponType.bow, WeaponType.arrow));
    }

    [Test]
    public void Dualfist_training_gloves_returns_DUALFIST_not_dual_stick()
    {
        // weapongrp.tsv:2368 — Training Gloves handness=7 weapon_type=5
        CombatStyleProfile dualfist = CombatStyleProfileResolver.Resolve(
            new Weapongrp { WeaponType = WeaponType.dualfist, Handness = 7 },
            weaponItemId: 2368);
        Assert.IsTrue(dualfist.IsDualAnimSuffix, "dualfist uses the dual swing anim suffix in retail");
        Assert.AreEqual(
            "DUALFIST",
            WeaponShotSectionResolver.Resolve(dualfist, WeaponType.dualfist, WeaponType.none));
    }

    [Test]
    public void Dual_swords_return_DUAL_stick_section()
    {
        CombatStyleProfile dual = CombatStyleProfileResolver.Resolve(
            new Weapongrp { WeaponType = WeaponType.dual, Handness = 3 },
            weaponItemId: 2525);
        Assert.AreEqual(
            "DUAL",
            WeaponShotSectionResolver.Resolve(dual, WeaponType.dual, WeaponType.dual));
    }

    [Test]
    public void Starter_fist_handness3_uses_DUAL_not_DUALFIST()
    {
        // weapongrp.tsv:244 — starter fist handness=3 weapon_type=5 (Pawn WT_DUAL, not WT_DUALFIST)
        CombatStyleProfile fist = CombatStyleProfileResolver.Resolve(
            new Weapongrp { WeaponType = WeaponType.fist, Handness = 3 },
            weaponItemId: 244);
        Assert.IsTrue(fist.IsDualAnimSuffix);
        Assert.AreEqual(
            "DUAL",
            WeaponShotSectionResolver.Resolve(fist, WeaponType.fist, WeaponType.none));
    }
}