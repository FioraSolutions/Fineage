using System;
using System.Reflection;
using System.Text.RegularExpressions;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Regression tests for #2633: Character Select (Lobby) must propagate WeaponEnchant from
/// CharacterRosterMsg -> LobbyCharacter -> CharSelectInfoPackage -> PlayerAppearance and
/// attach/configure WeaponGlowView on lobby pawns (which have no Entity component).
/// </summary>
public sealed class LobbyEnchantGlowEditModeTests
{
    const int TestWeaponItemId = 6364;
    ItemTable _savedItems;
    GameObject _pawn;

    [SetUp]
    public void SetUp()
    {
        _savedItems = TablePacketServices.Items;
        EnchantEffectTable.LoadText(EnchantEffectTable.DefaultEnvText);

        var items = new ItemTable();
        var grp = new Weapongrp
        {
            ObjectId = TestWeaponItemId,
            GlowSpec = new WeaponGlowSpec(
                TestWeaponItemId,
                false,
                new WeaponGlowHandSpec(
                    "LineageWeapons.rangesample",
                    new Vector3(2.0f, 1.5f, 1.5f),
                    new Vector3(11.5f, 0f, 0f),
                    "LineageEffect.c_u004",
                    Vector3.zero,
                    1f,
                    1.3f),
                default)
        };
        items.Weapons[TestWeaponItemId] = new Weapon(TestWeaponItemId, new ItemName(), grp);
        TablePacketServices.Bind(items: items);
    }

    [TearDown]
    public void TearDown()
    {
        if (_pawn != null)
        {
            UnityEngine.Object.DestroyImmediate(_pawn);
            _pawn = null;
        }

        if (_savedItems != null)
            TablePacketServices.Bind(items: _savedItems);
    }

    [Test]
    public void CharacterRoster_codec_roundtrips_weapon_enchant_and_accepts_legacy_payload_without_tail()
    {
        var paperdoll = new int[NetPaperdoll.Count];
        paperdoll[NetPaperdoll.RightHand] = TestWeaponItemId;

        var msg = new CharacterRosterMsg
        {
            Characters = new[]
            {
                new CharacterSummaryNet
                {
                    CharacterId = 101,
                    Slot = 0,
                    Name = "EnchantedHero",
                    ClassId = 0,
                    Race = 0,
                    Sex = 0,
                    Level = 76,
                    WeaponItemId = TestWeaponItemId,
                    WeaponEnchant = 10,
                    Paperdoll = paperdoll
                },
                new CharacterSummaryNet
                {
                    CharacterId = 102,
                    Slot = 1,
                    Name = "PlainHero",
                    ClassId = 0,
                    Race = 0,
                    Sex = 1,
                    Level = 20,
                    WeaponItemId = TestWeaponItemId,
                    WeaponEnchant = 0,
                    Paperdoll = paperdoll
                }
            }
        };

        byte[] encoded = NetCodec.EncodeCharacterRoster(msg);
        CharacterRosterMsg decoded = NetCodec.DecodeCharacterRoster(encoded);

        Assert.AreEqual(2, decoded.Characters.Length);
        Assert.AreEqual(10, decoded.Characters[0].WeaponEnchant);
        Assert.AreEqual(0, decoded.Characters[1].WeaponEnchant);

        // Strip the backward-compatible weapon enchant tail (2-byte count + 2 * 4-byte ints).
        int tailBytes = 2 + decoded.Characters.Length * 4;
        var legacySlice = new ReadOnlySpan<byte>(encoded, 0, encoded.Length - tailBytes);
        CharacterRosterMsg legacyDecoded = NetCodec.DecodeCharacterRoster(legacySlice);

        Assert.AreEqual(2, legacyDecoded.Characters.Length);
        Assert.AreEqual("EnchantedHero", legacyDecoded.Characters[0].Name);
        Assert.AreEqual(0, legacyDecoded.Characters[0].WeaponEnchant);
        Assert.AreEqual(0, legacyDecoded.Characters[1].WeaponEnchant);
    }

    [Test]
    public void LobbyCharacterMap_and_ToSelectPackage_propagate_weapon_enchant_into_appearance()
    {
        var paperdoll = new int[NetPaperdoll.Count];
        paperdoll[NetPaperdoll.RightHand] = TestWeaponItemId;

        var summary = new CharacterSummaryNet
        {
            CharacterId = 42,
            Slot = 0,
            Name = "Gladiator",
            ClassId = 0,
            Race = 0,
            Sex = 0,
            Level = 78,
            WeaponItemId = TestWeaponItemId,
            WeaponEnchant = 12,
            Paperdoll = paperdoll
        };

        LobbyCharacter lobbyChar = LobbyCharacterMap.FromNetSummary(summary);
        Assert.AreEqual(12, lobbyChar.WeaponEnchant);

        CharSelectInfoPackage pkg = CharacterSelector.ToSelectPackage(lobbyChar);
        Assert.AreEqual(TestWeaponItemId, pkg.Appreance.RHand);
        Assert.AreEqual(12, pkg.Appreance.WeaponEnchant);
        Assert.AreEqual(12, pkg.Appreance.SlotEnchant[NetPaperdoll.RightHand]);
        Assert.AreEqual(12, pkg.EnchantId);

        var legacySummary = new NetCharacterSummary
        {
            CharacterId = 43,
            Name = "LegacyGladiator",
            WeaponItemId = TestWeaponItemId,
            WeaponEnchant = 7,
            Paperdoll = paperdoll
        };
        Assert.AreEqual(7, LobbyCharacterMap.FromSummary(legacySummary).WeaponEnchant);
    }

    [Test]
    public void UserGear_SyncEnchantGlows_with_explicit_appearance_configures_lobby_pawn_glow_for_plus_4_and_above()
    {
        const int lobbyLayer = 10;
        GameObject weaponGo = CreateLobbyPawnWithWeapon(lobbyLayer, out UserGear gear);

        var lobbyChar = new LobbyCharacter
        {
            Id = 55,
            Name = "LobbyPlusSeven",
            ClassId = 0,
            Race = 0,
            Sex = 0,
            WeaponItemId = TestWeaponItemId,
            WeaponEnchant = 7
        };
        CharSelectInfoPackage pkg = CharacterSelector.ToSelectPackage(lobbyChar);

        gear.SyncEnchantGlows(pkg.Appreance);

        WeaponGlowView view = weaponGo.GetComponent<WeaponGlowView>();
        Assert.IsNotNull(view, "Enchanted (+7) lobby weapon must attach WeaponGlowView even without Entity.");

        Transform glow = weaponGo.transform.Find(WeaponGlowView.ShellChildName);
        Assert.IsNotNull(glow, "Enchanted (+7) lobby weapon must create enchant_glow child.");
        Assert.IsTrue(glow.gameObject.activeSelf, "enchant_glow must be active for +7 weapon.");
        Assert.AreEqual(lobbyLayer, glow.gameObject.layer, "enchant_glow must inherit lobby pawn weapon layer.");

        Transform particles = weaponGo.transform.Find(WeaponGlowView.EffectAnchorName);
        Assert.IsNotNull(particles, "Enchanted (+7) lobby weapon must create enchant_particles child.");
        Assert.IsTrue(particles.gameObject.activeSelf, "enchant_particles must be active for +7 weapon.");
        Assert.AreEqual(lobbyLayer, particles.gameObject.layer, "enchant_particles must inherit lobby pawn weapon layer.");

        // Re-syncing with +3 (<4) must hide the glow and particles.
        pkg.Appreance.WeaponEnchant = 3;
        pkg.Appreance.SlotEnchant[NetPaperdoll.RightHand] = 3;
        gear.SyncEnchantGlows(pkg.Appreance);

        Assert.IsFalse(glow.gameObject.activeSelf, "enchant_glow must hide when weapon enchant drops below +4.");
        Assert.IsFalse(particles.gameObject.activeSelf, "enchant_particles must hide when weapon enchant drops below +4.");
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
            $"Weapon enchanted +{enchantLevel} (<4) should not attach WeaponGlowView.");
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
        UnityEngine.Object.DestroyImmediate(weaponGo.GetComponent<BoxCollider>());
        weaponGo.transform.localScale = new Vector3(0.83f, 0.05f, 0.12f);
        weaponGo.transform.SetParent(rightHandBone.transform, false);
        return weaponGo;
    }
}
