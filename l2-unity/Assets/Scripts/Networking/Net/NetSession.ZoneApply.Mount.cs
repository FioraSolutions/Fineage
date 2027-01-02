using Fineage.Net.Contract;

public sealed partial class NetSession
{
    const int RideMountAction = 1;
    const int RideDismountAction = 2;

    internal void ApplyRide(RideNetMsg msg)
    {
        if (msg == null)
            return;

        QueueApplyIncomingPacketServices.Queue(() =>
        {
            World world = WorldApplyPacketServices.GameWorld;
            if (world == null)
            {
                FineageLog.Error(FineageLogCategory.Net, "ApplyRide: GameWorld is null.");
                return;
            }

            Entity entity = world.GetEntityNoLockSync(msg.ObjectId);
            if (entity == null)
                return;

            MountVisualSync.ApplyRidePacket(entity, msg.Action, msg.MountKind);
        });
    }

    internal void ApplyPlayerActionState(PlayerActionStateNetMsg msg)
    {
        if (msg == null)
            return;

        QueueApplyIncomingPacketServices.Queue(() =>
        {
            ActionAvailabilityPacketServices.Availability.ApplyPlayerActionState(
                msg.PetOut,
                msg.MountablePet,
                msg.Mounted,
                msg.CanRide,
                msg.MountKind,
                msg.PetControlObjectId);

            PlayerEntity local = DomainPacketServices.LocalPlayer;
            if (local == null)
                return;
            if (msg.Mounted)
                MountVisualSync.ApplyMountKind(local, msg.MountKind);
            else
                MountVisualSync.ApplyMountKind(local, InterludeMountKind.None);
        });
    }
}