using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

public partial class HitManager
{
    public void RememberLocalAttack(AttackDto dto)
    {
        PlayerEntity player = DomainPacketServices.LocalPlayer;
        if (player == null || dto == null)
            return;
        Entity target = player.GetTargetEntity();
        if (target == null)
            target = ResolveEntityFromWorld(dto.TargetId);
        SchedulePacketHits(player, target, dto);
    }
}
