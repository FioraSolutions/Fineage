using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer.Unity;
using Object = UnityEngine.Object;

public sealed partial class StriderRideService
{
    public bool IsRiding(Entity rider)
    {
        return rider != null && rider.Identity != null && _seats.ContainsKey(rider.Identity.Id);
    }

    public void LateTick()
    {
        if (_seats.Count == 0)
            return;

        _gone.Clear();
        foreach (KeyValuePair<int, Seat> pair in _seats)
        {
            Seat seat = pair.Value;
            if (seat.Rider == null || seat.Mount == null)
            {
                _gone.Add(pair.Key);
                continue;
            }
            Place(seat);
        }

        for (int i = 0; i < _gone.Count; i++)
            Dismount(_gone[i]);
    }

    public bool TryMount(Entity rider)
    {
        return TryMount(rider, InterludeMountKind.Strider);
    }

    bool TryMountInternal(Entity rider, byte mountKind)
    {
        if (rider == null || rider.Identity == null)
            return false;
        int id = rider.Identity.Id;

        GameObject prefab = LoadMountPrefab(mountKind);
        if (prefab == null)
            return false;

        GameObject mount = UnityEngine.Object.Instantiate(prefab);
        mount.name = InterludeMountKind.IsFlyingMount(mountKind) ? "wyvern_ride" : "strider_ride";
        DisableGameplay(mount);
        Transform bone = FindChild(mount.transform, SeatBone);
        if (bone == null)
        {
            Debug.LogError(
                "[StriderRideService] Seat bone '" + SeatBone + "' missing on mount prefab '"
                + prefab.name + "' mountKind=" + mountKind + ".");
            UnityEngine.Object.Destroy(mount);
            return false;
        }

        Seat seat = new Seat
        {
            Rider = rider,
            Mount = mount,
            Bone = bone,
            Animator = mount.GetComponentInChildren<Animator>(),
            MountKind = mountKind
        };
        if (seat.Animator != null)
        {
            seat.Animator.Play("wait", 0, 0f);
            seat.Animator.Update(0f);
        }

        ApplyMountFlightMode(seat, enable: true);
        PlayerMountRideAnim.ApplyRidingBodyClip(rider, mountKind);
        Place(seat);
        AttachChildren(seat);
        _seats.Add(id, seat);
        HideOwnedMountPets(seat);
        ActionAvailabilityPacketServices.Availability.NoteClientMountedVisual(true);
        return true;
    }
}
