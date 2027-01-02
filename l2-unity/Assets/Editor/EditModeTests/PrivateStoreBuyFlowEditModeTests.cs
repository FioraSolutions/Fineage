using System.Collections.Generic;
using Fineage.Net.Contract;
using NUnit.Framework;

/// <summary>Private-store purchase / sell-to / manage-buy dealer and TX row mapping (Refs #3008).</summary>
public sealed class PrivateStoreBuyFlowEditModeTests
{
    static Product Row(int objId, int itemId, int count, int price, int enchant = 0)
    {
        return new Product(0, objId, count, (int)EnumType2.TYPE2_OTHER, 0, 0, enchant, price, itemId);
    }

    [Test]
    public void Transfer_mode_private_store_purchase_matches_npc_buy()
    {
        Assert.AreEqual(
            ShopTransferMode.NpcMerchantBuy,
            ShopPanelTransfer.ResolveMode(ProductType.PrivateStorePurchase, isModifySell: false));
    }

    [Test]
    public void Transfer_mode_private_store_sell_to_consumes_bag()
    {
        Assert.AreEqual(
            ShopTransferMode.PlayerBagCommit,
            ShopPanelTransfer.ResolveMode(ProductType.PrivateStoreSellTo, isModifySell: true));
        Assert.AreEqual(
            ShopTransferMode.PlayerBagCommit,
            ShopPanelTransfer.ResolveMode(ProductType.PrivateStoreManageBuy, isModifySell: true));
    }

    [Test]
    public void Purchase_rows_carry_store_inventory_object_id()
    {
        var cart = new List<Product> { Row(901, 57, 3, 8), Row(902, 200, 1, 40, 4) };
        PrivateStoreSellRowNet[] rows = PrivateStoreCartRows.ToPurchaseRows(cart);
        Assert.AreEqual(2, rows.Length);
        Assert.AreEqual(901, rows[0].InventoryObjectId);
        Assert.AreEqual(57, rows[0].ItemId);
        Assert.AreEqual(3, rows[0].Count);
        Assert.AreEqual(8, rows[0].Price);
        Assert.AreEqual(4, rows[1].EnchantLevel);
    }

    [Test]
    public void Manage_buy_rows_use_item_id_count_price()
    {
        var cart = new List<Product> { Row(0, 57, 10_000, 7) };
        PrivateStoreBuyRowNet[] rows = PrivateStoreCartRows.ToManageBuyRows(cart);
        Assert.AreEqual(1, rows.Length);
        Assert.AreEqual(57, rows[0].ItemId);
        Assert.AreEqual(10_000, rows[0].Count);
        Assert.AreEqual(7, rows[0].Price);
    }

    [Test]
    public void Sell_list_mapping_builds_products_with_object_id()
    {
        var list = new NetPrivateStoreSellList
        {
            StoreObjectId = 55,
            Items = new[]
            {
                new NetPrivateStoreSellRow
                {
                    InventoryObjectId = 700,
                    ItemId = 57,
                    Count = 2,
                    Price = 100,
                    EnchantLevel = 0
                }
            }
        };

        List<Product> products = NetPrivateStoreProducts.FromSellList(list);
        Assert.AreEqual(1, products.Count);
        Assert.AreEqual(700, products[0].ObjId);
        Assert.AreEqual(57, products[0].ItemId);
        Assert.AreEqual(2, products[0].Count);
        Assert.AreEqual(100, products[0].Price);
        Assert.AreEqual((int)EnumType2.TYPE2_MONEY, products[0].Type2);
    }

    [Test]
    public void Player_store_registry_classifies_buy_and_sell_stores()
    {
        NetPlayerStoreRegistry.Reset();
        NetPlayerStoreRegistry.Note(new PrivateStoreInfoNetMsg
        {
            ObjectId = 10,
            StoreType = PrivateStoreProtocolClient.TypeSell,
            Message = "S"
        });
        NetPlayerStoreRegistry.Note(new PrivateStoreInfoNetMsg
        {
            ObjectId = 11,
            StoreType = PrivateStoreProtocolClient.TypeBuy,
            Message = "B"
        });

        Assert.IsTrue(NetPlayerStoreRegistry.IsSellStore(10));
        Assert.IsFalse(NetPlayerStoreRegistry.IsBuyStore(10));
        Assert.IsTrue(NetPlayerStoreRegistry.IsBuyStore(11));
        Assert.IsTrue(NetPlayerStoreRegistry.IsBrowsingStore(11));
    }
}