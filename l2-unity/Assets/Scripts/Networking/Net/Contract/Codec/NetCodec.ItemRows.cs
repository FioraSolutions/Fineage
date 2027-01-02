namespace Fineage.Net.Contract
{
    public static partial class NetCodec
    {
        /// <summary>aCis Interlude item row tail: augmentation options then shadow mana minutes (-1 N/A).</summary>
        static void WriteItemListInventoryRow(Writer w, ItemListEntryNet row)
        {
            w.WriteInt32(row.ObjectId);
            w.WriteInt32(row.ItemId);
            w.WriteInt32(row.Count);
            w.WriteInt32(row.EnchantLevel);
            w.WriteInt32(row.EquippedSlot);
            w.WriteString(row.BodySlot ?? "");
            w.WriteString(row.Kind ?? "");
            w.WriteString(row.Icon ?? "");
            w.WriteString(row.WeaponType ?? "");
            w.WriteString(row.ArmorType ?? "");
            w.WriteInt32(row.Option1);
            w.WriteInt32(row.Option2);
            w.WriteInt32(row.Mana);
        }

        static void ReadItemListInventoryRowCore(ref Reader r, ItemListEntryNet row)
        {
            row.ObjectId = r.ReadInt32();
            row.ItemId = r.ReadInt32();
            row.Count = r.ReadInt32();
            row.EnchantLevel = r.ReadInt32();
            row.EquippedSlot = r.ReadInt32();
            row.BodySlot = r.ReadString();
            row.Kind = r.ReadString();
            row.Icon = r.ReadString();
            row.WeaponType = r.ReadString();
            row.ArmorType = r.ReadString();
            ReadItemRowOptionAugmentationAndManaMandatory(ref r, row);
        }

        static void WriteInventoryUpdateRow(Writer w, InventoryUpdateEntryNet row)
        {
            w.WriteInt32(row.Change);
            w.WriteInt32(row.ObjectId);
            w.WriteInt32(row.ItemId);
            w.WriteInt32(row.Count);
            w.WriteInt32(row.EnchantLevel);
            w.WriteInt32(row.EquippedSlot);
            w.WriteString(row.BodySlot ?? "");
            w.WriteString(row.Kind ?? "");
            w.WriteString(row.Icon ?? "");
            w.WriteString(row.WeaponType ?? "");
            w.WriteString(row.ArmorType ?? "");
            w.WriteInt32(row.Option1);
            w.WriteInt32(row.Option2);
            w.WriteInt32(row.Mana);
        }

        static void ReadInventoryUpdateRowCore(ref Reader r, InventoryUpdateEntryNet row)
        {
            row.Change = r.ReadInt32();
            row.ObjectId = r.ReadInt32();
            row.ItemId = r.ReadInt32();
            row.Count = r.ReadInt32();
            row.EnchantLevel = r.ReadInt32();
            row.EquippedSlot = r.ReadInt32();
            row.BodySlot = r.ReadString();
            row.Kind = r.ReadString();
            row.Icon = r.ReadString();
            row.WeaponType = r.ReadString();
            row.ArmorType = r.ReadString();
            ReadItemRowOptionAugmentationAndManaMandatory(ref r, row);
        }

        static void WriteWarehouseItemListRow(Writer w, ItemListEntryNet row)
        {
            w.WriteInt32(row.ObjectId);
            w.WriteInt32(row.ItemId);
            w.WriteInt32(row.Count);
            w.WriteInt32(row.EnchantLevel);
            w.WriteInt32(row.EquippedSlot);
            w.WriteString(row.BodySlot ?? "");
            w.WriteString(row.Kind ?? "");
            w.WriteString(row.Icon ?? "");
            w.WriteString(row.WeaponType ?? "");
            w.WriteString(row.ArmorType ?? "");
            w.WriteInt32(row.Mana);
        }

        static void ReadWarehouseItemListRowCore(ref Reader r, ItemListEntryNet row)
        {
            row.ObjectId = r.ReadInt32();
            row.ItemId = r.ReadInt32();
            row.Count = r.ReadInt32();
            row.EnchantLevel = r.ReadInt32();
            row.EquippedSlot = r.ReadInt32();
            row.BodySlot = r.ReadString();
            row.Kind = r.ReadString();
            row.Icon = r.ReadString();
            row.WeaponType = r.ReadString();
            row.ArmorType = r.ReadString();
            row.Mana = r.ReadInt32();
        }

        static void ReadItemRowOptionAugmentationAndManaMandatory(ref Reader r, ItemListEntryNet row)
        {
            row.Option1 = r.ReadInt32();
            row.Option2 = r.ReadInt32();
            row.Mana = r.ReadInt32();
        }

        static void ReadItemRowOptionAugmentationAndManaMandatory(ref Reader r, InventoryUpdateEntryNet row)
        {
            row.Option1 = r.ReadInt32();
            row.Option2 = r.ReadInt32();
            row.Mana = r.ReadInt32();
        }
    }
}