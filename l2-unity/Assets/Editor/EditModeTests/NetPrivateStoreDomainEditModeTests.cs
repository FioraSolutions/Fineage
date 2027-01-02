using Fineage.Net.Contract;
using NUnit.Framework;
using System.Reflection;

public sealed class NetPrivateStoreDomainEditModeTests
{
    [SetUp]
    public void SetUp()
    {
        NetPrivateStoreSession.Reset();
        NetPlayerStoreRegistry.Reset();
    }

    [Test]
    public void ListSell_apply_populates_session_and_event()
    {
        NetPrivateStoreSellList received = default;
        bool fired = false;
        void Handler(NetPrivateStoreSellList list)
        {
            received = list;
            fired = true;
        }

        NetPrivateStoreSession.SellListReceived += Handler;
        try
        {
            NetPrivateStoreApply.ApplyPrivateStoreListSell(new PrivateStoreListSellNetMsg
            {
                StoreObjectId = 101,
                StoreName = "Shop",
                BuyerAdena = 90,
                Items = new[] { new PrivateStoreSellRowNet { ItemId = 57, Price = 1, Count = 1 } }
            });
        }
        finally
        {
            NetPrivateStoreSession.SellListReceived -= Handler;
        }

        Assert.IsTrue(fired);
        Assert.IsTrue(NetPrivateStoreSession.HasSellList);
        Assert.AreEqual(101, received.StoreObjectId);
        Assert.AreEqual(90, received.BuyerAdena);
        Assert.AreEqual(1, received.Items.Length);
    }

    [Test]
    public void ListBuy_apply_populates_session()
    {
        NetPrivateStoreApply.ApplyPrivateStoreListBuy(new PrivateStoreListBuyNetMsg
        {
            StoreObjectId = 202,
            StoreAdena = 500,
            Items = new[] { new PrivateStoreBuyRowNet { ItemId = 57, Count = 3, Price = 5 } }
        });

        Assert.IsTrue(NetPrivateStoreSession.HasBuyList);
        Assert.AreEqual(202, NetPrivateStoreSession.BuyList.StoreObjectId);
        Assert.AreEqual(5, NetPrivateStoreSession.BuyList.Items[0].Price);
    }

    [Test]
    public void StoreInfo_close_clears_open_list_for_that_owner()
    {
        NetPrivateStoreApply.ApplyPrivateStoreListSell(new PrivateStoreListSellNetMsg { StoreObjectId = 9 });
        Assert.IsTrue(NetPrivateStoreSession.HasSellList);

        int cleared = 0;
        NetPrivateStoreSession.Cleared += () => cleared++;
        NetPrivateStoreApply.ApplyPrivateStoreInfo(new PrivateStoreInfoNetMsg
        {
            ObjectId = 9,
            StoreType = PrivateStoreProtocolClient.TypeNone,
            Message = ""
        });

        Assert.IsFalse(NetPrivateStoreSession.HasSellList);
        Assert.AreEqual(1, cleared);
    }

    [Test]
    public void ResetActiveWorldClientState_clears_private_store_session()
    {
        NetPrivateStoreApply.ApplyPrivateStoreListBuy(new PrivateStoreListBuyNetMsg { StoreObjectId = 1 });
        Assert.IsTrue(NetPrivateStoreSession.HasBuyList);

        NetSession session = NetSession.CreateForCompositionRoot(NoOpZoneSessionClipAudio.Instance);
        try
        {
            typeof(NetSession).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.Invoke(session, null);
            typeof(NetSession).GetMethod("ResetActiveWorldClientState", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.Invoke(session, null);
        }
        finally
        {
            if (session != null)
                UnityEngine.Object.DestroyImmediate(session.gameObject);
        }

        Assert.IsFalse(NetPrivateStoreSession.HasBuyList);
        Assert.IsFalse(NetPrivateStoreSession.HasSellList);
    }
}