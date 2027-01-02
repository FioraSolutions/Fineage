using Fineage.Net.Contract;
using UnityEngine;

/// <summary>Applies private-store zone packets to registry, session state, and world nameplates.</summary>
public static class NetPrivateStoreApply
{
    public static void ApplyPrivateStoreListSell(PrivateStoreListSellNetMsg msg)
    {
        if (msg == null)
            return;

        NetPrivateStoreSellList list = NetPrivateStoreMappings.ToSellList(msg);
        NetPrivateStoreSession.ApplySellList(list);
        QueueApplyIncomingPacketServices.Queue(() => NetPrivateStoreUi.OpenSellStoreBrowse(list));
    }

    public static void ApplyPrivateStoreListBuy(PrivateStoreListBuyNetMsg msg)
    {
        if (msg == null)
            return;

        NetPrivateStoreBuyList list = NetPrivateStoreMappings.ToBuyList(msg);
        NetPrivateStoreSession.ApplyBuyList(list);
        QueueApplyIncomingPacketServices.Queue(() => NetPrivateStoreUi.OpenBuyStoreBrowse(list));
    }

    public static void ApplyPrivateStoreInfo(PrivateStoreInfoNetMsg msg)
    {
        if (msg == null)
            return;

        NetPlayerStoreRegistry.Note(msg);

        if (!PrivateStoreProtocolClient.IsOpen((byte)msg.StoreType))
            NetPrivateStoreSession.NoteStoreClosed(msg.ObjectId);

        QueueApplyIncomingPacketServices.Queue(() =>
        {
            World world = WorldApplyIncomingPacketServices.GameWorld;
            if (world == null)
            {
                FineageLog.Error(FineageLogCategory.Net, "PrivateStoreInfo: GameWorld is null.");
                return;
            }

            Entity entity = world.GetEntityNoLockSync(msg.ObjectId);
            if (entity == null || entity.Identity == null)
            {
                FineageLog.Warn(
                    FineageLogCategory.Net,
                    $"PrivateStoreInfo: entity objectId={msg.ObjectId} not found.");
                return;
            }

            if (!PrivateStoreProtocolClient.IsOpen((byte)msg.StoreType))
            {
                entity.Identity.Title = "";
                return;
            }

            entity.Identity.Title = msg.Message ?? "";
            string color = PrivateStoreTitleStyles.ColorForStoreType(msg.StoreType);
            if (!string.IsNullOrEmpty(color))
                entity.Identity.TitleColor = color;
        });
    }
}