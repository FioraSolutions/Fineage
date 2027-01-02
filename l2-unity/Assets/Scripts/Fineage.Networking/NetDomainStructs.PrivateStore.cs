using System;

/// <summary>Client-side private-store list snapshots (from zone RX, UI-neutral).</summary>
public struct NetPrivateStoreSellRow
{
    public int InventoryObjectId;
    public int ItemId;
    public long Count;
    public long Price;
    public int EnchantLevel;
}

public struct NetPrivateStoreSellList
{
    public int StoreObjectId;
    public string StoreName;
    public string Message;
    public int Packaged;
    public long BuyerAdena;
    public NetPrivateStoreSellRow[] Items;
}

public struct NetPrivateStoreBuyRow
{
    public int ItemId;
    public long Count;
    public long Price;
}

public struct NetPrivateStoreBuyList
{
    public int StoreObjectId;
    public string StoreName;
    public string Message;
    public long StoreAdena;
    public NetPrivateStoreBuyRow[] Items;
}