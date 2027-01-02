using Fineage.Net.Contract;
using NUnit.Framework;

/// <summary>Private-store opcode codec roundtrips (0x038D–0x0395).</summary>
public sealed class PrivateStoreNetCodecEditModeTests
{
    [Test]
    public void SetPrivateStoreSell_roundtrip()
    {
        var msg = new SetPrivateStoreSellNetMsg
        {
            Message = "Sale",
            Packaged = 1,
            Items = new[]
            {
                new PrivateStoreSellRowNet
                {
                    InventoryObjectId = 10,
                    ItemId = 57,
                    Count = 5,
                    Price = 100,
                    EnchantLevel = 3
                }
            }
        };
        var back = NetCodec.DecodeSetPrivateStoreSell(NetCodec.EncodeSetPrivateStoreSell(msg));
        Assert.AreEqual(msg.Message, back.Message);
        Assert.AreEqual(msg.Packaged, back.Packaged);
        Assert.AreEqual(1, back.Items.Length);
        Assert.AreEqual(10, back.Items[0].InventoryObjectId);
        Assert.AreEqual(3, back.Items[0].EnchantLevel);
    }

    [Test]
    public void PrivateStoreListRequest_roundtrip()
    {
        var msg = new PrivateStoreListRequestNetMsg { StoreObjectId = 42 };
        var back = NetCodec.DecodePrivateStoreListRequest(NetCodec.EncodePrivateStoreListRequest(msg));
        Assert.AreEqual(42, back.StoreObjectId);
    }

    [Test]
    public void PrivateStoreBuy_roundtrip()
    {
        var msg = new PrivateStoreBuyNetMsg
        {
            StoreObjectId = 77,
            Items = new[] { new PrivateStoreSellRowNet { InventoryObjectId = 1, Count = 2, Price = 50 } }
        };
        var back = NetCodec.DecodePrivateStoreBuy(NetCodec.EncodePrivateStoreBuy(msg));
        Assert.AreEqual(77, back.StoreObjectId);
        Assert.AreEqual(50, back.Items[0].Price);
    }

    [Test]
    public void PrivateStoreListSell_roundtrip()
    {
        var msg = new PrivateStoreListSellNetMsg
        {
            StoreObjectId = 88,
            StoreName = "Vendor",
            Message = "Cheap",
            Packaged = 0,
            BuyerAdena = 1200,
            Items = new[] { new PrivateStoreSellRowNet { ItemId = 57, Count = 1, Price = 9 } }
        };
        var back = NetCodec.DecodePrivateStoreListSell(NetCodec.EncodePrivateStoreListSell(msg));
        Assert.AreEqual(msg.StoreName, back.StoreName);
        Assert.AreEqual(msg.BuyerAdena, back.BuyerAdena);
    }

    [Test]
    public void SetPrivateStoreBuy_roundtrip()
    {
        var msg = new SetPrivateStoreBuyNetMsg
        {
            Message = "Want",
            Items = new[] { new PrivateStoreBuyRowNet { ItemId = 57, Count = 10, Price = 8 } }
        };
        var back = NetCodec.DecodeSetPrivateStoreBuy(NetCodec.EncodeSetPrivateStoreBuy(msg));
        Assert.AreEqual("Want", back.Message);
        Assert.AreEqual(8, back.Items[0].Price);
    }

    [Test]
    public void PrivateStoreSellTo_roundtrip()
    {
        var msg = new PrivateStoreSellToNetMsg
        {
            StoreObjectId = 55,
            Items = new[]
            {
                new PrivateStoreSellRowNet { InventoryObjectId = 3, ItemId = 57, Count = 1, Price = 8 }
            }
        };
        var back = NetCodec.DecodePrivateStoreSellTo(NetCodec.EncodePrivateStoreSellTo(msg));
        Assert.AreEqual(55, back.StoreObjectId);
        Assert.AreEqual(57, back.Items[0].ItemId);
    }

    [Test]
    public void PrivateStoreListBuy_roundtrip()
    {
        var msg = new PrivateStoreListBuyNetMsg
        {
            StoreObjectId = 66,
            StoreName = "Buyer",
            Message = "WTB",
            StoreAdena = 5000,
            Items = new[] { new PrivateStoreBuyRowNet { ItemId = 57, Count = 100, Price = 7 } }
        };
        var back = NetCodec.DecodePrivateStoreListBuy(NetCodec.EncodePrivateStoreListBuy(msg));
        Assert.AreEqual(msg.StoreAdena, back.StoreAdena);
        Assert.AreEqual(100, back.Items[0].Count);
    }
}