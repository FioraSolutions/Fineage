using NUnit.Framework;

/// <summary>
/// #2562: shield without a right-hand weapon must use the 1HS pawn stance (not Hand / dual-punch), matching Interlude WT_1HS.
/// </summary>
public sealed class ShieldOnlyStance2562EditModeTests
{
    const int ImperialCrusaderShield = 6377;

    [OneTimeSetUp]
    public void LoadCatalogs() => LineageWarriorAnimAlias.EnsureLoaded();

    [Test]
    public void Imperial_crusader_shield_body_token_is_1HS_not_hand()
    {
        WeapongrpTable table = WeapongrpTable.TryLoadForEditModeTests();
        Assert.IsTrue(table.WeaponGrps.TryGetValue(ImperialCrusaderShield, out Weapongrp grp));
        Assert.AreEqual(0, grp.Handness, "precondition: shield weapongrp handness is 0");
        Assert.AreEqual(WeaponType.shield, grp.WeaponType);

        Assert.AreEqual(1, LineageWarriorBodyWeapon.PawnWeaponIndex(grp));
        Assert.AreEqual("1HS", LineageWarriorBodyWeapon.BodyToken("MFighter", ImperialCrusaderShield, grp));
    }

    [Test]
    public void Shield_weapongrp_resolves_1HS_combat_style()
    {
        var shield = new Weapongrp { WeaponType = WeaponType.shield, Handness = 0 };
        CombatStyleProfile profile = CombatStyleProfileResolver.Resolve(shield, ImperialCrusaderShield);
        Assert.IsTrue(profile.IsResolved);
        Assert.AreEqual("1HS", profile.AnimSuffix);
        Assert.IsFalse(profile.IsDualAnimSuffix);
    }

    [Test]
    public void Bare_hand_paperdoll_stays_hand()
    {
        CombatStyleProfile profile = CombatStyleProfileResolver.ResolveEquippedPaperdoll(null, null, null);
        Assert.AreEqual("hand", profile.AnimSuffix);
    }

    [Test]
    public void Shield_only_paperdoll_matches_sword_plus_shield_suffix()
    {
        WeapongrpTable table = WeapongrpTable.TryLoadForEditModeTests();
        Assert.IsTrue(table.WeaponGrps.TryGetValue(ImperialCrusaderShield, out Weapongrp shieldGrp));

        var shieldWeapon = new Weapon(ImperialCrusaderShield, new ItemName(), shieldGrp);
        int swordId = FirstHandnessOneMeleeWeapon();
        Assert.IsTrue(table.WeaponGrps.TryGetValue(swordId, out Weapongrp swordGrp));
        var swordWeapon = new Weapon(swordId, new ItemName(), swordGrp);

        CombatStyleProfile shieldOnly =
            CombatStyleProfileResolver.ResolveEquippedPaperdoll(null, null, shieldWeapon);
        CombatStyleProfile swordAndShield =
            CombatStyleProfileResolver.ResolveEquippedPaperdoll(swordWeapon, null, shieldWeapon);

        Assert.AreEqual("1HS", shieldOnly.AnimSuffix);
        Assert.AreEqual(swordAndShield.AnimSuffix, shieldOnly.AnimSuffix);
    }

    [Test]
    public void Shield_only_locomotion_and_attack_state_names_use_1HS_suffix()
    {
        const string suffix = "1HS";
        Assert.AreEqual("wait_1HS", PlayerLocomotionPose.Resolve(suffix, PlayerLocomotionPose.WaitFamily));
        Assert.AreEqual("atkwait_1HS", PlayerLocomotionPose.Resolve(suffix, PlayerLocomotionPose.AtkWaitFamily));
        Assert.AreNotEqual(
            PlayerLocomotionPose.Resolve("hand", PlayerLocomotionPose.WaitFamily),
            PlayerLocomotionPose.Resolve(suffix, PlayerLocomotionPose.WaitFamily));
    }

    static int FirstHandnessOneMeleeWeapon()
    {
        WeapongrpTable table = WeapongrpTable.TryLoadForEditModeTests();
        foreach (var kv in table.WeaponGrps)
        {
            Weapongrp grp = kv.Value;
            if (grp == null || grp.WeaponType == WeaponType.shield || grp.WeaponType == WeaponType.bow)
                continue;
            if (grp.Handness == 1)
                return kv.Key;
        }

        Assert.Fail("no handness-1 melee weapon in Weapongrp_interlude.txt");
        return 0;
    }
}