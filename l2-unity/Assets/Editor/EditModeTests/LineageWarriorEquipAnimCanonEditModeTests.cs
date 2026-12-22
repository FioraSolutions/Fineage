using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2289 / DeepSeek review: GetEquipAnimName must append canonical weapon tokens (1HS, not 1hs) from LineageWarrior.int WaitAnimName[handness].
/// </summary>
public sealed class LineageWarriorEquipAnimCanonEditModeTests
{
    [OneTimeSetUp]
    public void LoadCatalogs() => LineageWarriorAnimAlias.EnsureLoaded();

    [Test]
    public void Body_token_of_the_equipped_weapon_row_returns_canonical_suffixes_for_all_stances()
    {
        WeapongrpTable table = WeapongrpTable.TryLoadForEditModeTests();
        foreach ((int handness, string expected) in new (int, string)[]
        {
            (1, "1HS"), (2, "2HS"), (3, "dual"), (4, "pole"), (5, "bow"), (7, "hand"),
        })
        {
            int itemId = FirstPlayerWeaponWithHandness(handness);
            // The function AnimationManager.GetEquipAnimName and the Entity locomotion token use for the equipped weapon.
            Assert.AreEqual(expected, LineageWarriorBodyWeapon.BodyToken("MFighter", itemId, table.WeaponGrps[itemId]),
                "handness " + handness + " item " + itemId + " on MFighter");
        }
    }

    static int FirstPlayerWeaponWithHandness(int handness)
    {
        WeapongrpTable table = WeapongrpTable.TryLoadForEditModeTests();
        if (table?.WeaponGrps == null)
            throw new InvalidOperationException("LineageWarriorEquipAnim test: Weapongrp_interlude.txt not loaded");
        foreach (var kv in table.WeaponGrps)
        {
            if (kv.Value != null && kv.Value.Handness == handness)
                return kv.Key;
        }
        throw new InvalidOperationException("LineageWarriorEquipAnim test: no weapongrp row with handness " + handness);
    }
}