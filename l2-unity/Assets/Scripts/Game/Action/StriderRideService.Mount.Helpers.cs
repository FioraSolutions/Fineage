using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer.Unity;
using Object = UnityEngine.Object;

public sealed partial class StriderRideService
{
    public void Dismount(Entity rider)
    {
        if (rider == null || rider.Identity == null)
            return;
        Dismount(rider.Identity.Id);
    }

    public void SetMountGait(int objectId, bool running)
    {
        Seat seat;
        if (!_seats.TryGetValue(objectId, out seat) || seat.Animator == null || seat.Running == running)
            return;
        seat.Running = running;
        seat.Animator.CrossFade(running ? "run" : "wait", 0.12f, 0);
    }

    static void ApplyMountFlightMode(Seat seat, bool enable)
    {
        if (seat?.Rider?.Identity == null)
            return;

        if (enable && InterludeMountKind.IsFlyingMount(seat.MountKind))
        {
            seat.SavedInsideZone = seat.Rider.Identity.InsideZone;
            seat.SavedInsideZoneValid = true;
            seat.Rider.Identity.InsideZone = 2;
            return;
        }

        if (!enable && seat.SavedInsideZoneValid)
        {
            seat.Rider.Identity.InsideZone = seat.SavedInsideZone;
            seat.SavedInsideZoneValid = false;
        }
    }

    static void HideOwnedMountPets(Seat seat)
    {
        Entity[] entities = UnityEngine.Object.FindObjectsByType<Entity>(FindObjectsSortMode.None);
        for (int i = 0; i < entities.Length; i++)
        {
            Entity entity = entities[i];
            if (entity == null || entity.Identity == null || entity == seat.Rider)
                continue;
            if (seat.Mount != null && entity.gameObject == seat.Mount)
                continue;
            if (!entity.Identity.Owned || !entity.gameObject.activeInHierarchy)
                continue;
            int npcId = entity.Identity.NpcId;
            if (npcId != 12526 && npcId != 12527 && npcId != 12528 && npcId != WyvernTemplateNpcId)
                continue;
            if (MoveAllCharactersPacketServices.Moves != null)
                MoveAllCharactersPacketServices.Moves.Forget(entity.Identity.Id);
            entity.gameObject.SetActive(false);
            seat.HiddenPets.Add(entity.gameObject);
        }
    }

    static void StandPet(Entity pet)
    {
        if (pet == null)
            return;
        if (pet.Identity != null && MoveAllCharactersPacketServices.Moves != null)
            MoveAllCharactersPacketServices.Moves.Forget(pet.Identity.Id);
        if (EntityActionPacketServices.Actions != null)
            EntityActionPacketServices.Actions.Set(pet, EntityActionKind.Idle, null);
        Animator animator = pet.GetComponentInChildren<Animator>(true);
        if (animator == null)
            return;
        animator.Play("wait", 0, 0f);
        animator.Update(0f);
    }
}
