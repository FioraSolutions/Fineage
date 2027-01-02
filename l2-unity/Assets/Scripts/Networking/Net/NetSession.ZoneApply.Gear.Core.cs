using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using Fineage.Net.Contract;
using UnityEngine;

public sealed partial class NetSession
{
    /// <summary>
    /// Mobius GetItem (Item.pickupMe): any creature, own or not, picked the ground item up. The one path that plays the
    /// pickup motion; the zone sends it before the item's EntityDespawn (#2189).
    /// </summary>
    internal void ApplyGetItem(GetItemNetMsg msg)
    {
        DeleteObjectGroundApplyService deleteObjectGround = _deleteObjectGround;
        if (deleteObjectGround == null)
        {
            Debug.LogError("[GetItem] ground apply service is not wired; picker=" + msg.PickerObjectId + " item=" + msg.ItemObjectId);
            return;
        }

        deleteObjectGround.ApplyPickup(msg.PickerObjectId, msg.ItemObjectId);

        if (msg.PickerObjectId > 0 && msg.PickerObjectId == SessionObjectId)
            QuestTutorialClientEvents.TryFireByTrigger(InterludeTutorialClientEventTrigger.ItemPickedUp);
    }

    internal void ApplyDropItem(DropItemNetMsg drop)
    {
        if (drop == null)
            return;
        if (!TryGatePresenceRefresh("DropItem", drop.EntityValue, drop.EntityGeneration, allowSelfWithoutGen: false))
            return;

        DropItemDto dto = DropItemDto.FromNet(
            drop.DropperObjectId,
            (int)drop.EntityValue,
            drop.ItemId,
            drop.X,
            drop.Y,
            drop.Z,
            drop.Stackable,
            drop.Count,
            0);
        if (_presence != null) _presence.ApplyDropItem(dto);
        else DropItemApplyIncomingPacketServices.ApplyDropItem(dto);
    }

    internal void ApplyInventoryUpdate(InventoryUpdateNetMsg update, System.ReadOnlySpan<byte> payload)
    {
        byte[] body = NetCodec.EncodeInventoryUpdate(update);
        int version = CharacterInventory.ReadVersionTail(payload, body);
        if (version < 0)
        {
            Debug.LogError(
                "[Inventory] InventoryUpdate tail is unreadable; expected 0 or 4 bytes after the body, payload="
                + payload.Length + " body=" + body.Length);
        }
        InventoryUpdateEntryNet[] src = update.Changes ?? System.Array.Empty<InventoryUpdateEntryNet>();
        var rows = new NetInventoryChange[src.Length];
        for (int i = 0; i < src.Length; i++)
        {
            InventoryUpdateEntryNet row = src[i];
            rows[i] = new NetInventoryChange
            {
                Change = row.Change,
                ObjectId = row.ObjectId,
                ItemId = row.ItemId,
                Count = row.Count,
                EquippedSlot = row.EquippedSlot,
                EnchantLevel = row.EnchantLevel,
                BodySlot = row.BodySlot ?? "",
                Kind = row.Kind ?? "",
                Icon = row.Icon ?? "",
                WeaponType = row.WeaponType ?? "",
                ArmorType = row.ArmorType ?? "",
                Mana = row.Mana
            };
        }

        NetGearSession.NoteInventoryUpdate(rows, version);
    }

    internal static void NoteReject(string code, string message)
    {
        string line = NetEnchant.ClearsWindow(code)
            ? NetEnchant.Notice(code, message)
            : NetRejectLines.Resolve(code, message);
        if (!string.IsNullOrEmpty(line))
            NetChatFeed.NoteSystem(line);
        if (NetEnchant.ClearsWindow(code))
            ItemEnchantPacketServices.Enchant?.AbortZone();
        SkillActivationGate.OnReject(code);
    }

    internal void ApplyPlayerStats(PlayerStatsMsg msg)
    {
        if (msg == null)
            return;
        if (!TryGatePresenceRefresh("PlayerStats", msg.EntityValue, msg.EntityGeneration, allowSelfWithoutGen: true))
            return;

        // Prefer live entity; if world tile not loaded yet, patch stashed PlayerInfo for spawn.
        PlayerEntity local = DomainPacketServices.LocalPlayer;
        PlayerStats stats = local != null ? local.Stats as PlayerStats : null;
        PlayerStatus status = local != null ? local.Status as PlayerStatus : null;

        PlayerInfoInterlude playerInfo = ZoneCommands.LocalPlayerInfo;
        if (stats == null && playerInfo.Stats != null)
            stats = playerInfo.Stats;
        if (status == null && playerInfo.Status != null)
            status = playerInfo.Status;

        if (stats == null)
            return;

        stats.Level = msg.Level;
        stats.Exp = msg.Exp;
        stats.Sp = msg.Sp;
        stats.MaxHp = msg.MaxHp;
        stats.MaxMp = msg.MaxMp;
        stats.MaxCp = msg.MaxCp;
        if (status != null)
        {
            status.SetHp(msg.Hp);
            status.SetMp(msg.Mp);
            status.Cp = msg.Cp;
            PlayerResourceCaps.ReconcilePlayerVitals(stats, status);
        }

        CharacterInfoWindow characterInfo = HudCorePacketServices.CharacterInfo;
        if (characterInfo != null)
            characterInfo.UpdateValues();
        NetCraftSession.UpdateMpFromPlayer(msg.Mp, msg.MaxMp);
    }
}
