using NUnit.Framework;
using UnityEngine;

public sealed class LobbyEnchantGlowEditModeTests
{
    const int TestWeaponItemId = 2500; // dark_legions_edge: rangesample + c_u004

    GameObject _pawn;
    ItemTable _items;

    [SetUp]
    public void SetUp()
    {
        EnchantEffectTable.LoadText(EnchantEffectTable.DefaultEnvText);
        var grp = new Weapongrp
        {
            GlowSpec = new WeaponGlowSpec(
                TestWeaponItemId,
                false,
                new WeaponGlowHandSpec(
                    "LineageWeapons.rangesample",
                    new Vector3(1.5f, 0.8f, 0.8f),
                    new Vector3(11.5f, 0f, 0f),
                    "LineageEffect.c_u004",
                    Vector3.zero,
                    1f,
                    1.3f),
                default)
        };
        var weapon = new Weapon(TestWeaponItemId, null, grp);
        _items = new ItemTable();
        _items.Weapons[TestWeaponItemId] = weapon;
        TablePacketServices.Items = _items;
    }

    [TearDown]
    public void TearDown()
    {
        if (_pawn != null)
            Object.DestroyImmediate(_pawn);
        TablePacketServices.Items = null;
        WeaponGlowView.ClearSharedShellCacheForTests();
    }

    [Test]
    public void UserGear_SyncEnchantGlows_applies_weapon_shell_and_effect_on_lobby_pawn()
    {
        GameObject weaponGo = CreateLobbyPawnWithWeapon(8, out UserGear gear);

        var lobbyChar = new LobbyCharacter
        {
            Id = 55,
            Name = "LobbyPlus16",
            ClassId = 0,
            Race = 0,
            Sex = 0,
            WeaponItemId = TestWeaponItemId,
            WeaponEnchant = 16
        };
        CharSelectInfoPackage pkg = CharacterSelector.ToSelectPackage(lobbyChar);

        gear.SyncEnchantGlows(pkg.Appreance);

        WeaponGlowView view = weaponGo.GetComponent<WeaponGlowView>();
        Assert.IsNotNull(view, "Enchanted +16 lobby weapon must attach WeaponGlowView.");
        Transform shell = weaponGo.transform.Find(WeaponGlowView.ShellChildName);
        Transform effect = weaponGo.transform.Find(WeaponGlowView.EffectAnchorName);
        Assert.IsNotNull(shell, "enchant_shell child must exist at +16.");
        Assert.IsTrue(shell.gameObject.activeSelf, "enchant_shell must be active at +16.");
        Assert.IsNotNull(effect, "enchant_effect anchor must exist at +16.");
        Assert.IsTrue(effect.gameObject.activeSelf, "enchant_effect must be active at +16.");
        Assert.AreEqual(8, shell.gameObject.layer, "enchant_shell must inherit lobby pawn layer.");

        lobbyChar.WeaponEnchant = 3;
        pkg = CharacterSelector.ToSelectPackage(lobbyChar);
        gear.SyncEnchantGlows(pkg.Appreance);

        Assert.IsFalse(shell.gameObject.activeSelf, "enchant_shell must hide when weapon enchant drops below +4.");
        Assert.IsFalse(effect.gameObject.activeSelf, "enchant_effect must hide when weapon enchant drops below +4.");
    }

    [TestCase(0)]
    [TestCase(3)]
    public void UserGear_SyncEnchantGlows_leaves_unenchanted_lobby_weapons_without_glow(int enchantLevel)
    {
        GameObject weaponGo = CreateLobbyPawnWithWeapon(0, out UserGear gear);

        var lobbyChar = new LobbyCharacter
        {
            Id = 56,
            Name = "LobbyUnenchanted",
            ClassId = 0,
            Race = 0,
            Sex = 0,
            WeaponItemId = TestWeaponItemId,
            WeaponEnchant = enchantLevel
        };
        CharSelectInfoPackage pkg = CharacterSelector.ToSelectPackage(lobbyChar);

        gear.SyncEnchantGlows(pkg.Appreance);

        Assert.IsNull(
            weaponGo.GetComponent<WeaponGlowView>(),
            "Weapon enchanted +" + enchantLevel + " (<4) should not attach WeaponGlowView.");
        Assert.IsNull(weaponGo.transform.Find(WeaponGlowView.ShellChildName));
    }

    GameObject CreateLobbyPawnWithWeapon(int layer, out UserGear gear)
    {
        _pawn = new GameObject("lobby-pawn-enchant-test");
        _pawn.layer = layer;
        gear = _pawn.AddComponent<UserGear>();

        var rightHandBone = new GameObject("Weapon_R_Bone");
        rightHandBone.layer = layer;
        rightHandBone.transform.SetParent(_pawn.transform, false);

        GameObject weaponGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
        weaponGo.name = Gear.weaponName + TestWeaponItemId;
        weaponGo.layer = layer;
        Object.DestroyImmediate(weaponGo.GetComponent<BoxCollider>());
        weaponGo.transform.localScale = new Vector3(0.83f, 0.05f, 0.12f);
        weaponGo.transform.SetParent(rightHandBone.transform, false);
        return weaponGo;
    }
}
