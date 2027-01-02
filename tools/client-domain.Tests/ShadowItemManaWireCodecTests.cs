using Fineage.Net.Contract;
using Xunit;

namespace Fineage.Client.Domain.Tests;

public sealed class ShadowItemManaWireCodecTests
{
    const int ShadowBlade = 8821;

    [Fact]
    public void ItemList_multi_row_round_trips_shadow_and_normal_mana_with_version_tail()
    {
        var list = new ItemListNetMsg
        {
            Items =
            [
                new ItemListEntryNet
                {
                    ObjectId = 10,
                    ItemId = 57,
                    Count = 500,
                    EquippedSlot = -1,
                    BodySlot = "none",
                    Kind = "etc",
                    Mana = ShadowItemWireMana.LifeNotApplicable
                },
                new ItemListEntryNet
                {
                    ObjectId = 11,
                    ItemId = ShadowBlade,
                    Count = 1,
                    EquippedSlot = 7,
                    BodySlot = "lrhand",
                    Kind = "weapon",
                    WeaponType = "sword",
                    Mana = ShadowItemWireMana.ToWireMana(5400)
                }
            ]
        };

        byte[] body = NetCodec.EncodeItemList(list);
        byte[] wire = InventoryVersionTail.Append(body, 2);
        ItemListNetMsg decoded = NetCodec.DecodeItemList(wire);
        Assert.Equal(body, NetCodec.EncodeItemList(decoded));
        Assert.Equal(ShadowItemWireMana.LifeNotApplicable, decoded.Items[0].Mana);
        Assert.Equal(90, decoded.Items[1].Mana);
        Assert.Equal(2, CharacterInventory.ReadVersionTail(wire, NetCodec.EncodeItemList(decoded)));
    }

    [Fact]
    public void InventoryUpdate_multi_row_round_trips_mana_and_preserves_version_tail()
    {
        var update = new InventoryUpdateNetMsg
        {
            Changes =
            [
                new InventoryUpdateEntryNet
                {
                    Change = 1,
                    ObjectId = 10,
                    ItemId = 57,
                    Count = 1,
                    BodySlot = "none",
                    Kind = "etc",
                    Mana = ShadowItemWireMana.LifeNotApplicable
                },
                new InventoryUpdateEntryNet
                {
                    Change = 1,
                    ObjectId = 42,
                    ItemId = ShadowBlade,
                    Count = 1,
                    EquippedSlot = 7,
                    BodySlot = "lrhand",
                    Kind = "weapon",
                    Mana = ShadowItemWireMana.ToWireMana(599)
                }
            ]
        };

        byte[] body = NetCodec.EncodeInventoryUpdate(update);
        byte[] wire = InventoryVersionTail.Append(body, 3);
        InventoryUpdateNetMsg decoded = NetCodec.DecodeInventoryUpdate(wire);
        Assert.Equal(body, NetCodec.EncodeInventoryUpdate(decoded));
        Assert.Equal(ShadowItemWireMana.LifeNotApplicable, decoded.Changes[0].Mana);
        Assert.Equal(10, decoded.Changes[1].Mana);
        Assert.Equal(3, CharacterInventory.ReadVersionTail(wire, NetCodec.EncodeInventoryUpdate(decoded)));
    }

    [Fact]
    public void Warehouse_item_rows_include_shadow_mana()
    {
        var deposit = NetCodec.DecodeWarehouseDepositList(NetCodec.EncodeWarehouseDepositList(
            new WarehouseDepositListNetMsg
            {
                NpcObjectId = 1,
                Items =
                [
                    new ItemListEntryNet
                    {
                        ObjectId = 5,
                        ItemId = ShadowBlade,
                        Count = 1,
                        EnchantLevel = 0,
                        EquippedSlot = -1,
                        Mana = ShadowItemWireMana.ToWireMana(4321)
                    }
                ]
            }));
        Assert.Equal(ShadowItemWireMana.ToWireMana(4321), Assert.Single(deposit.Items!).Mana);
    }

    [Fact]
    public void Trade_offer_update_roundtrips_shadow_mana()
    {
        var msg = new TradeOfferUpdateNetMsg
        {
            IsOwn = 1,
            InventoryObjectId = 99,
            ItemId = ShadowBlade,
            Count = 1,
            EnchantLevel = 0,
            Mana = ShadowItemWireMana.ToWireMana(120)
        };
        var decoded = NetCodec.DecodeTradeOfferUpdate(NetCodec.EncodeTradeOfferUpdate(msg));
        Assert.Equal(2, decoded.Mana);
    }
}