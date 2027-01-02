using System;
using System.IO;

namespace Fineage.Net.Contract
{
    public static partial class NetCodec
    {
        /// <summary>
        /// Mandatory per-row tail (lockstep with Unity client). Fixed width so a trailing
        /// <see cref="InventoryVersionTail"/> (4 bytes after the body) is never consumed as item fields.
        /// </summary>
        static (int Option1, int Option2, int Mana) ReadMandatoryItemRowAugmentationAndManaTail(ref Reader r) =>
            (r.ReadInt32(), r.ReadInt32(), r.ReadInt32());

        static void WriteItemListInventoryRow(Writer w, ItemListEntryNet? row)
        {
            row ??= new ItemListEntryNet();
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
            (row.Option1, row.Option2, row.Mana) = ReadMandatoryItemRowAugmentationAndManaTail(ref r);
        }

        static void WriteInventoryUpdateRow(Writer w, InventoryUpdateEntryNet? row)
        {
            row ??= new InventoryUpdateEntryNet();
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
            (row.Option1, row.Option2, row.Mana) = ReadMandatoryItemRowAugmentationAndManaTail(ref r);
        }

        static void WriteWarehouseItemListRow(Writer w, ItemListEntryNet? row)
        {
            row ??= new ItemListEntryNet();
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
    }
}