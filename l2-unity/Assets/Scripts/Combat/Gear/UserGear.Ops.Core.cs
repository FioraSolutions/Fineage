using UnityEngine;

public partial class UserGear : Gear
{
    public void SyncEquippedArmor(PlayerAppearance appearance)
    {
        if (appearance == null)
            return;

        int chestId = appearance.Chest != 0 ? appearance.Chest : ItemTable.NAKED_CHEST;
        int glovesId = appearance.Gloves != 0 ? appearance.Gloves : ItemTable.NAKED_GLOVES;
        int feetId = appearance.Feet != 0 ? appearance.Feet : ItemTable.NAKED_BOOTS;

        Armor chestArmor = TablePacketServices.Items.GetArmor(chestId);
        bool fullBody = chestArmor != null &&
            ArmorVisualResolver.ResolveBodySlot(chestArmor) == ItemSlot.fullarmor;

        EquipArmor(chestId, fullBody ? ItemSlot.fullarmor : ItemSlot.chest);

        if (!fullBody)
        {
            int legsId = appearance.Legs != 0 ? appearance.Legs : ItemTable.NAKED_LEGS;
            EquipArmor(legsId, ItemSlot.legs);
        }

        EquipArmor(glovesId, ItemSlot.gloves);
        EquipArmor(feetId, ItemSlot.feet);
        SyncEquippedAccessories(appearance);
    }

    public void SyncEquippedAccessories(PlayerAppearance appearance)
    {
        if (appearance == null || _armorDresser == null)
            return;

        PaperDollSelection doll = appearance.PaperDoll;
        int hairId = doll.Item_Hair;
        int hair2Id = doll.Item_Hair2 != 0 ? doll.Item_Hair2 : doll.Item_Face;

        bool hairAll = false;
        if (hairId != 0)
        {
            Armor hairArmor = TablePacketServices.Items.GetArmor(hairId);
            ItemSlot resolved = hairArmor != null
                ? ArmorVisualResolver.ResolveBodySlot(hairArmor)
                : ItemSlot.hat1;
            hairAll = resolved == ItemSlot.hairall;
            EquipArmor(hairId, hairAll ? ItemSlot.hairall : ItemSlot.hat1);
        }
        else
        {
            _armorDresser.ClearAccessory(ItemSlot.hat1);
        }

        if (!hairAll)
        {
            if (hair2Id != 0)
                EquipArmor(hair2Id, ItemSlot.hat2);
            else
                _armorDresser.ClearAccessory(ItemSlot.hat2);
        }
    }

    static ItemSlot ResolveEquipSlot(Armor armor, ItemSlot fallback)
    {
        ItemSlot body = ArmorVisualResolver.ResolveBodySlot(armor);
        if (ArmorBodySlots.IsDressable(body))
            return body;
        return ArmorBodySlots.Normalize(fallback);
    }
}
