using UnityEngine;

/// <summary>Apply mount / dismount visuals from UserInfo mount type or Ride packets.</summary>
public static class MountVisualSync
{
    public static void ApplyMountKind(Entity entity, byte mountKind)
    {
        if (entity == null || entity.Identity == null)
            return;

        StriderRideService ride = AnimationPacketServices.StriderRide;
        if (ride == null)
        {
            Debug.LogError("[MountVisualSync] StriderRideService is not bound.");
            return;
        }

        if (!InterludeMountKind.IsRiding(mountKind))
        {
            if (ride.IsRiding(entity))
                ride.Dismount(entity);
            return;
        }

        if (ride.IsRiding(entity))
        {
            if (ride.GetMountKind(entity) == mountKind)
                return;
            ride.Dismount(entity);
        }

        if (!ride.TryMount(entity, mountKind))
        {
            Debug.LogError(
                "[MountVisualSync] TryMount failed objectId=" + entity.Identity.Id
                + " mountKind=" + mountKind + ".");
        }
    }

    public static void ApplyRidePacket(Entity entity, byte action, byte mountKind)
    {
        if (entity == null)
            return;

        StriderRideService ride = AnimationPacketServices.StriderRide;
        if (ride == null)
        {
            Debug.LogError("[MountVisualSync] StriderRideService is not bound.");
            return;
        }

        if (action == 2)
        {
            ride.Dismount(entity);
            return;
        }

        if (action != 1)
            return;

        byte kind = mountKind != InterludeMountKind.None ? mountKind : InterludeMountKind.Strider;
        ApplyMountKind(entity, kind);
    }
}