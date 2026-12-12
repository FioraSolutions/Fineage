using System.Reflection;
using Fineage.Net.Contract;
using NUnit.Framework;

/// <summary>
/// #2189: another character's pickup must reach this client as the zone's GetItem (Mobius Item.pickupMe, Item.java:249),
/// handled by the same path as the own pickup. The old local guess (remember my own PickupRequest id, play the pickup
/// motion only when that id despawns) never fired for anyone else.
/// </summary>
public sealed class GetItemPickupEditModeTests
{
    [Test]
    public void GetItem_frame_decodes_to_the_picker_and_the_item()
    {
        var envelope = new PacketEnvelope
        {
            Opcode = NetOpcode.GetItem,
            Payload = NetCodec.EncodeGetItem(new GetItemNetMsg { PickerObjectId = 268435457, ItemObjectId = 1073741900, X = 1, Y = 2, Z = 3 })
        };

        var packet = NetZonePacketDecoder.Decode(envelope);

        var msg = packet.Body as GetItemNetMsg;
        Assert.IsNotNull(msg, "GetItem must have a decoder entry");
        Assert.AreEqual(268435457, msg.PickerObjectId);
        Assert.AreEqual(1073741900, msg.ItemObjectId);
    }

    [Test]
    public void Pickup_has_one_path_the_zone_GetItem_and_no_local_pending_pickup_guess()
    {
        const BindingFlags all = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        Assert.IsNotNull(typeof(NetSession).GetMethod("ApplyGetItem", all), "NetSession.ApplyGetItem is the pickup entry");
        Assert.IsNull(typeof(NetSession).GetMethod("TryTakePendingPickup", all), "own-pickup guessing path must not exist");
        Assert.IsNull(typeof(NetSession).GetField("_pendingPickupObjectId", all), "own-pickup guessing state must not exist");
    }
}
