using System;

/// <summary>
/// Last private-store list snapshots from zone RX, plus events for UI layers (PR 2–3).
/// Cleared on disconnect, world reset, and when the tracked store closes.
/// </summary>
public static class NetPrivateStoreSession
{
    public static bool HasSellList { get; private set; }
    public static NetPrivateStoreSellList SellList { get; private set; }

    public static bool HasBuyList { get; private set; }
    public static NetPrivateStoreBuyList BuyList { get; private set; }

    /// <summary>Fired on every <see cref="ApplySellList"/> with the new snapshot.</summary>
    public static event Action<NetPrivateStoreSellList> SellListReceived;

    /// <summary>Fired on every <see cref="ApplyBuyList"/> with the new snapshot.</summary>
    public static event Action<NetPrivateStoreBuyList> BuyListReceived;

    /// <summary>Fired when browse/manage private-store client state is cleared.</summary>
    public static event Action Cleared;

    public static void ApplySellList(NetPrivateStoreSellList list)
    {
        HasSellList = true;
        SellList = list;
        SellListReceived?.Invoke(list);
    }

    public static void ApplyBuyList(NetPrivateStoreBuyList list)
    {
        HasBuyList = true;
        BuyList = list;
        BuyListReceived?.Invoke(list);
    }

    /// <summary>When a store closes, drop any open list for that owner object id.</summary>
    public static void NoteStoreClosed(int storeObjectId)
    {
        if (storeObjectId <= 0)
            return;

        bool changed = false;
        if (HasSellList && SellList.StoreObjectId == storeObjectId)
        {
            HasSellList = false;
            SellList = default;
            changed = true;
        }

        if (HasBuyList && BuyList.StoreObjectId == storeObjectId)
        {
            HasBuyList = false;
            BuyList = default;
            changed = true;
        }

        if (changed)
            Cleared?.Invoke();
    }

    public static void Reset()
    {
        bool had = HasSellList || HasBuyList;
        HasSellList = false;
        HasBuyList = false;
        SellList = default;
        BuyList = default;
        if (had)
            Cleared?.Invoke();
    }
}