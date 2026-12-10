using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using Fineage.Net.Contract;
using UnityEngine;

public sealed partial class NetSession
{
    internal void ApplyWarehouseDepositList(WarehouseDepositListNetMsg list)
    {
        NetNpcWindows.ApplyWarehouseDepositList(new NetWarehouseDepositList
        {
            NpcObjectId = list.NpcObjectId,
            FeePerLine = list.FeePerLine,
            SlotsUsed = list.SlotsUsed,
            SlotsMax = list.SlotsMax,
            Adena = list.Adena,
            Items = MapWarehouseItems(list.Items)
        });
    }

    internal void ApplyWarehouseWithdrawList(WarehouseWithdrawListNetMsg list)
    {
        NetNpcWindows.ApplyWarehouseWithdrawList(new NetWarehouseWithdrawList
        {
            NpcObjectId = list.NpcObjectId,
            SlotsUsed = list.SlotsUsed,
            SlotsMax = list.SlotsMax,
            InventorySlotsUsed = list.InventorySlotsUsed,
            InventorySlotsMax = list.InventorySlotsMax,
            CurrentWeight = list.CurrentWeight,
            MaxWeight = list.MaxWeight,
            Items = MapWarehouseItems(list.Items)
        });
    }

    /// <summary>QuestList → the one journal store; QuestTreeWnd and the quest marks follow <see cref="QuestJournalState.Changed"/>.</summary>
    internal void ApplyQuestList(QuestListNetMsg list) => QuestJournalState.ApplyQuestList(list);

    internal void ApplyAcquireSkillList(AcquireSkillListNetMsg list)
    {
        AcquireSkillEntryNet[] rows = list.Skills ?? System.Array.Empty<AcquireSkillEntryNet>();
        var ids = new int[rows.Length];
        var next = new int[rows.Length];
        var max = new int[rows.Length];
        var sp = new int[rows.Length];
        var requirements = new int[rows.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            AcquireSkillEntryNet row = rows[i] ?? new AcquireSkillEntryNet();
            ids[i] = row.SkillId;
            next[i] = row.NextLevel;
            max[i] = row.MaxLevel;
            sp[i] = row.SpCost;
            requirements[i] = row.Requirements;
        }

        NetNpcWindows.ApplyAcquireSkillList(
            AcquireSkillListDto.FromNet(list.SkillType, ids, next, max, sp, requirements));
    }

    internal void ApplyAcquireSkillInfo(AcquireSkillInfoNetMsg info)
    {
        AcquireSkillRequirementNet[] reqs = info.Requirements ?? System.Array.Empty<AcquireSkillRequirementNet>();
        var types = new int[reqs.Length];
        var itemIds = new int[reqs.Length];
        var counts = new long[reqs.Length];
        var unks = new int[reqs.Length];
        for (int i = 0; i < reqs.Length; i++)
        {
            AcquireSkillRequirementNet req = reqs[i] ?? new AcquireSkillRequirementNet();
            types[i] = req.Type;
            itemIds[i] = req.ItemId;
            counts[i] = req.Count;
            unks[i] = req.Unk;
        }

        NetNpcWindows.ApplyAcquireSkillInfo(
            AcquireSkillInfoDto.FromNet(info.SkillId, info.Level, info.SpCost, info.SkillType, types, itemIds, counts, unks));
    }

    internal void ApplyEnchantSkillList(EnchantSkillListNetMsg list)
    {
        EnchantSkillListEntryNet[] rows = list?.Skills ?? System.Array.Empty<EnchantSkillListEntryNet>();
        NetNpcWindows.ApplyEnchantSkillList(rows);
    }

    internal void ApplyEnchantSkillInfo(EnchantSkillInfoNetMsg info)
    {
        if (info == null)
            return;
        NetNpcWindows.ApplyEnchantSkillInfo(info);
    }

    internal void ApplyEnchantResult(EnchantResultNetMsg result)
    {
        NetNpcWindows.ApplyEnchantResult(new NetEnchantResult
        {
            Result = result.Result,
            EnchantLevel = result.EnchantLevel,
            ObjectId = result.ObjectId,
            CrystalItemId = result.CrystalItemId,
            CrystalCount = result.CrystalCount
        });
    }

    static NetItemEntry[] MapWarehouseItems(ItemListEntryNet[] items)
    {
        if (items == null || items.Length == 0)
            return System.Array.Empty<NetItemEntry>();
        var rows = new NetItemEntry[items.Length];
        for (int i = 0; i < items.Length; i++)
        {
            rows[i] = new NetItemEntry
            {
                ObjectId = items[i].ObjectId,
                ItemId = items[i].ItemId,
                Count = items[i].Count,
                EquippedSlot = items[i].EquippedSlot,
                EnchantLevel = items[i].EnchantLevel,
                BodySlot = "none",
                Kind = "etc",
                Icon = "",
                WeaponType = "",
                ArmorType = ""
            };
        }

        return rows;
    }
}
