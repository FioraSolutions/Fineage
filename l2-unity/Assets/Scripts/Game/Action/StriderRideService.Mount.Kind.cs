using UnityEngine;

public sealed partial class StriderRideService
{
    public byte GetMountKind(Entity rider)
    {
        if (rider == null || rider.Identity == null)
            return InterludeMountKind.None;
        Seat seat;
        if (!_seats.TryGetValue(rider.Identity.Id, out seat))
            return InterludeMountKind.None;
        return seat.MountKind;
    }

    public bool IsWyvernRiding(Entity rider)
    {
        return InterludeMountKind.IsFlyingMount(GetMountKind(rider));
    }

    public void ForgetRider(int objectId)
    {
        if (_seats.ContainsKey(objectId))
            Dismount(objectId);
    }

    public bool TryMount(Entity rider, byte mountKind)
    {
        if (!InterludeMountKind.IsRiding(mountKind))
        {
            if (rider != null && IsRiding(rider))
                Dismount(rider);
            return false;
        }

        if (rider == null || rider.Identity == null)
            return false;

        int id = rider.Identity.Id;
        if (_seats.TryGetValue(id, out Seat existing))
        {
            if (existing.MountKind == mountKind)
                return true;
            Dismount(id);
        }

        return TryMountInternal(rider, mountKind);
    }
}