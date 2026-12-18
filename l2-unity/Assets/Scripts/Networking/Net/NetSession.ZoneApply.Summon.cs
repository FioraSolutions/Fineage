using Fineage.Net.Contract;

public sealed partial class NetSession
{
    internal void ApplySummonInfo(SummonInfoNetMsg msg)
    {
        if (msg == null)
            return;
        QueueApplyIncomingPacketServices.Queue(() =>
        {
            ActionAvailabilityPacketServices.Availability.NoteSummon(
                (byte)msg.Kind,
                msg.NpcId,
                msg.Dead,
                msg.Mountable);
            // Mobius PetStatusShow / PetInfo / PetStatusUpdate: the owner's summon window (PetStatusWnd).
            PetStatusPacketServices.ApplySummonInfo(msg);
            PetWindowPacketServices.ApplySummonInfo(msg);
        });
    }

    internal void ApplySummonGone(SummonGoneNetMsg msg)
    {
        if (msg == null)
            return;
        QueueApplyIncomingPacketServices.Queue(() =>
        {
            ActionAvailabilityPacketServices.Availability.NoteSummonDismissed((byte)msg.Kind);
            // Mobius PetDelete: the summon window closes with the summon.
            PetStatusPacketServices.ApplySummonGone(msg);
            PetWindowPacketServices.ApplySummonGone(msg);
        });
    }
}
