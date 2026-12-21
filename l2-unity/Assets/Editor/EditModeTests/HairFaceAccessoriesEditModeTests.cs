using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2636 — Hair / face / full-head (hairall) accessory slot resolution and 3D mesh attachment
/// for Interlude accessories (Party Mask 5808, Cat Ear 6843, Circlet of Aden 6840,
/// The Lord's Crown 6841, Santa's Hat 7836/9138).
/// </summary>
public sealed class HairFaceAccessoriesEditModeTests
{
    const int PartyMaskId = 5808;
    const int CircletOfAdenId = 6840;
    const int LordsCrownId = 6841;
    const int CatEarId = 6843;
    const int SantasHatId = 7836;
    const int SantasHatAltId = 9138;

    static Armor MakeAccessoryArmor(int id, ItemSlot slot)
    {
        var grp = new Armorgrp
        {
            ObjectId = id,
            BodyPart = slot,
            Icon = "icon.accessory_test"
        };
        return new Armor(id, new ItemName(), grp);
    }

    [Test]
    public void Interlude_Armorgrp_maps_hair_face_and_hairall_accessories_with_models()
    {
        var table = new ArmorgrpTable();
        table.ReadArmorInterlude();

        Armorgrp partyMask = table.GetArmor(PartyMaskId);
        Armorgrp circlet = table.GetArmor(CircletOfAdenId);
        Armorgrp crown = table.GetArmor(LordsCrownId);
        Armorgrp catEar = table.GetArmor(CatEarId);
        Armorgrp santasHat = table.GetArmor(SantasHatId);
        Armorgrp santasHatAlt = table.GetArmor(SantasHatAltId);

        Assert.IsNotNull(partyMask, "Party Mask 5808 must exist in Armorgrp_interlude.txt");
        Assert.AreEqual(ItemSlot.hat1, partyMask.BodyPart);
        StringAssert.Contains("partymask", partyMask.FirstModel[(int)CharacterRaceAnimation.MFighter]);

        Assert.IsNotNull(circlet, "Circlet of Aden 6840 must exist in Armorgrp_interlude.txt");
        Assert.AreEqual(ItemSlot.hat1, circlet.BodyPart);
        StringAssert.Contains("pledge_cap", circlet.FirstModel[(int)CharacterRaceAnimation.MFighter]);

        Assert.IsNotNull(crown, "The Lord's Crown 6841 must exist in Armorgrp_interlude.txt");
        Assert.AreEqual(ItemSlot.hat1, crown.BodyPart);
        StringAssert.Contains("crown_m001", crown.FirstModel[(int)CharacterRaceAnimation.MFighter]);

        Assert.IsNotNull(catEar, "Cat Ear 6843 must exist in Armorgrp_interlude.txt");
        Assert.AreEqual(ItemSlot.hat2, catEar.BodyPart);

        Assert.IsNotNull(santasHat, "Santa's Hat 7836 must exist in Armorgrp_interlude.txt");
        Assert.AreEqual(ItemSlot.hairall, santasHat.BodyPart);
        StringAssert.Contains("santas_cap", santasHat.FirstModel[(int)CharacterRaceAnimation.MFighter]);

        Assert.IsNotNull(santasHatAlt, "Santa's Hat 9138 must exist in Armorgrp_interlude.txt");
        Assert.AreEqual(ItemSlot.hairall, santasHatAlt.BodyPart);
    }

    [Test]
    public void ItemSlotParser_and_NetPaperdoll_resolve_hair_face_and_hairall_slots()
    {
        Assert.AreEqual(ItemSlot.hat1, ItemSlotParser.FromInterludeArmor(17));
        Assert.AreEqual(ItemSlot.hat2, ItemSlotParser.FromInterludeArmor(18));
        Assert.AreEqual(ItemSlot.hairall, ItemSlotParser.FromInterludeArmor(19));

        Assert.AreEqual(NetPaperdoll.Hair, NetPaperdoll.IndexForGearCell("hair"));
        Assert.AreEqual(NetPaperdoll.Hair, NetPaperdoll.IndexForGearCell("hat1"));
        Assert.AreEqual(NetPaperdoll.Hair, NetPaperdoll.IndexForGearCell("hairall"));
        Assert.AreEqual(NetPaperdoll.Hair, NetPaperdoll.IndexForGearCell("dhair"));
        Assert.AreEqual(NetPaperdoll.Hair2, NetPaperdoll.IndexForGearCell("hair2"));
        Assert.AreEqual(NetPaperdoll.Hair2, NetPaperdoll.IndexForGearCell("hat2"));
        Assert.AreEqual(NetPaperdoll.Face, NetPaperdoll.IndexForGearCell("face"));

        // Clicking the Hat2 ghost cell for a hairall accessory must unequip primary Hair (15).
        Assert.AreEqual(NetPaperdoll.Hair, NetPaperdoll.UnequipIndex(NetPaperdoll.Hair2, "hairall"));
        Assert.AreEqual(NetPaperdoll.Hair, NetPaperdoll.UnequipIndex(NetPaperdoll.Hair2, "dhair"));
        Assert.AreEqual(NetPaperdoll.Hair2, NetPaperdoll.UnequipIndex(NetPaperdoll.Hair2, "hair2"));
    }

    [Test]
    public void NetGearSession_ToItemInstance_maps_representative_accessories_to_correct_slots()
    {
        ItemInstance mask = NetGearSession.ToItemInstance(new CharacterInventory.Row
        {
            ObjectId = 101, ItemId = PartyMaskId, Count = 1,
            EquippedSlot = NetPaperdoll.Hair, BodySlot = "hair", Kind = "armor"
        }, 0);
        ItemInstance santa = NetGearSession.ToItemInstance(new CharacterInventory.Row
        {
            ObjectId = 102, ItemId = SantasHatId, Count = 1,
            EquippedSlot = NetPaperdoll.Hair, BodySlot = "hairall", Kind = "armor"
        }, 1);
        ItemInstance crown = NetGearSession.ToItemInstance(new CharacterInventory.Row
        {
            ObjectId = 103, ItemId = LordsCrownId, Count = 1,
            EquippedSlot = NetPaperdoll.Hair, BodySlot = "hair", Kind = "armor"
        }, 2);
        ItemInstance ear = NetGearSession.ToItemInstance(new CharacterInventory.Row
        {
            ObjectId = 104, ItemId = CatEarId, Count = 1,
            EquippedSlot = NetPaperdoll.Hair2, BodySlot = "hair2", Kind = "armor"
        }, 3);

        Assert.AreEqual(ItemSlot.hat1, mask.BodyPart);
        Assert.AreEqual(ItemCategory.ShieldArmor, mask.Category);
        Assert.AreEqual(ItemSlot.hairall, santa.BodyPart);
        Assert.AreEqual(ItemCategory.ShieldArmor, santa.Category);
        Assert.AreEqual(ItemSlot.hat1, crown.BodyPart);
        Assert.AreEqual(ItemSlot.hat2, ear.BodyPart);

        Assert.IsTrue(ArmorBodySlots.IsAccessory(ItemSlot.hat1));
        Assert.IsTrue(ArmorBodySlots.IsAccessory(ItemSlot.hat2));
        Assert.IsTrue(ArmorBodySlots.IsAccessory(ItemSlot.hairall));
        Assert.IsTrue(ArmorBodySlots.IsDressable(ItemSlot.hat1));
        Assert.IsTrue(ArmorBodySlots.IsDressable(ItemSlot.hat2));
        Assert.IsTrue(ArmorBodySlots.IsDressable(ItemSlot.hairall));
        Assert.IsFalse(ArmorBodySlots.IsBody(ItemSlot.hat1));
        Assert.IsFalse(ArmorBodySlots.IsBody(ItemSlot.hat2));
        Assert.IsFalse(ArmorBodySlots.IsBody(ItemSlot.hairall));
    }

    [Test]
    public void CharacterArmorDresser_attaches_replaces_and_unequips_hair_face_and_hairall_meshes()
    {
        var container = new GameObject("gear-container");
        var destroyed = new List<GameObject>();
        int syncCalls = 0;

        try
        {
            var dresser = new CharacterArmorDresser(container.transform);
            dresser.OnDestroyGameObject += go =>
            {
                destroyed.Add(go);
                Object.DestroyImmediate(go);
            };
            dresser.OnSyncMesh += () => syncCalls++;

            Armor maskArmor = MakeAccessoryArmor(PartyMaskId, ItemSlot.hat1);
            Armor earArmor = MakeAccessoryArmor(CatEarId, ItemSlot.hat2);
            Armor santaArmor = MakeAccessoryArmor(SantasHatId, ItemSlot.hairall);
            Armor crownArmor = MakeAccessoryArmor(LordsCrownId, ItemSlot.hat1);

            var maskMesh = new GameObject("MFighter_partymask_m000_a");
            var earMesh = new GameObject("MFighter_cat_ear_m000_a");
            maskMesh.SetActive(false);
            earMesh.SetActive(false);

            // Equip hat1 + hat2 simultaneously.
            dresser.ApplyAccessory(maskArmor, ItemSlot.hat1, maskMesh);
            dresser.ApplyAccessory(earArmor, ItemSlot.hat2, earMesh);

            Assert.IsTrue(dresser.IsArmorEquipped(maskArmor, ItemSlot.hat1));
            Assert.IsTrue(dresser.IsArmorEquipped(earArmor, ItemSlot.hat2));
            Assert.AreSame(container.transform, maskMesh.transform.parent);
            Assert.AreSame(container.transform, earMesh.transform.parent);
            Assert.IsTrue(maskMesh.activeSelf);
            Assert.IsTrue(earMesh.activeSelf);
            Assert.AreEqual(2, syncCalls);

            // Equip hairall (Santa's Hat) -> clears both hat1 and hat2 meshes.
            var santaMesh = new GameObject("MFighter_santas_cap_m002_a");
            dresser.ApplyAccessory(santaArmor, ItemSlot.hairall, santaMesh);

            Assert.IsTrue(dresser.IsArmorEquipped(santaArmor, ItemSlot.hairall));
            Assert.IsFalse(dresser.IsArmorEquipped(maskArmor, ItemSlot.hat1));
            Assert.IsFalse(dresser.IsArmorEquipped(earArmor, ItemSlot.hat2));
            Assert.AreSame(santaMesh, dresser.GetWornAccessoryMesh(ItemSlot.hairall));
            Assert.IsNull(dresser.GetWornAccessoryMesh(ItemSlot.hat2));
            Assert.Contains(maskMesh, destroyed);
            Assert.Contains(earMesh, destroyed);
            Assert.AreEqual(3, syncCalls);

            // Equip hat1 (Lord's Crown) -> replaces hairall cleanly.
            var crownMesh = new GameObject("MFighter_crown_m001_a");
            dresser.ApplyAccessory(crownArmor, ItemSlot.hat1, crownMesh);

            Assert.IsTrue(dresser.IsArmorEquipped(crownArmor, ItemSlot.hat1));
            Assert.IsFalse(dresser.IsArmorEquipped(santaArmor, ItemSlot.hairall));
            Assert.Contains(santaMesh, destroyed);
            Assert.AreSame(crownMesh, dresser.GetWornAccessoryMesh(ItemSlot.hat1));
            Assert.AreEqual(4, syncCalls);

            // Unequip hat1 -> destroys mesh cleanly without falling back to naked armor.
            dresser.UnequipAccessory(ItemSlot.hat1, LordsCrownId);

            Assert.IsFalse(dresser.IsArmorEquipped(crownArmor, ItemSlot.hat1));
            Assert.IsNull(dresser.GetWornAccessoryMesh(ItemSlot.hat1));
            Assert.Contains(crownMesh, destroyed);
            Assert.AreEqual(5, syncCalls);
        }
        finally
        {
            Object.DestroyImmediate(container);
        }
    }
}
