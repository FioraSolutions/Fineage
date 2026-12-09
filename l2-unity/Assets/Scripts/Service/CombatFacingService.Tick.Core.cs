using System.Collections.Generic;
using UnityEngine;
using VContainer;
using System;

public sealed partial class CombatFacingService
{
    private void Update()
    {
        if (_tracker == null || _tracker.ActiveCount == 0)
        {
            return;
        }

        PlayerController found = Player;
        IPlayerPawn player = found;
        bool localMoving = found != null && player.RunningToDestination;

        _tracker.Step(Time.deltaTime, ResolveLocalObjectId(), localMoving);
    }

    private static int ResolveLocalObjectId()
    {
        if (DomainPacketServices.LocalPlayer == null ||
            DomainPacketServices.LocalPlayer.Identity == null)
        {
            return 0;
        }

        return DomainPacketServices.LocalPlayer.Identity.Id;
    }
}
