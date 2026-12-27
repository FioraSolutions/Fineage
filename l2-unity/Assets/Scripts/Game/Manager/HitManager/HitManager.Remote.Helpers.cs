using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

public partial class HitManager
{
    /// <summary>
    /// Attack packet of a remote monster or user: the swing's rows wait for its clip's AnimNotify_AttackShot. The local
    /// player books through <see cref="RememberLocalAttack"/>.
    /// </summary>
    public void ArmRemoteMeleeHit(Entity attacker, Entity target, AttackDto dto)
    {
        if (dto == null || !(attacker is MonsterEntity || attacker is NpcEntity || attacker is UserEntity))
            return;
        SchedulePacketHits(attacker, target, dto);
    }

    void SchedulePacketHits(Entity attacker, Entity target, AttackDto packet)
    {
        if (attacker == null || attacker.Identity == null || packet == null)
            return;

        int hitCount = AttackHitPresentation.CountHits(packet);
        if (hitCount <= 0)
        {
            UnityEngine.Debug.LogError(
                "[Attack] packet has no hit rows attackerId=" + attacker.Identity.Id);
            return;
        }

        CombatDiagHooks.OnAttackPacket(attacker, target, packet);

        // #2457: a replaced swing shows its remaining rows (and applies their held HP) before the new one is booked.
        FlushRemoteMeleeHit(attacker);

        // New swing (melee or bow): the attacker's swing sounds re-arm and the packet's damage is booked, so the matching
        // StatusUpdate HP drop is not presented a second time as damage over time.
        CombatPipelineRuntime.OnAttackPacket(attacker, packet);

        int attackerId = attacker.Identity.Id;
        bool ranged = IsBowWeapon(attacker);
        AttackHitShotPlan shotPlan = AttackHitPresentation.ShotPlan(packet);
        if (CombatTrace.Enabled)
            CombatTrace.Write("hit.scheduled",
                "atk=" + attackerId + " tgt=" + packet.TargetId + " hits=" + hitCount +
                " shots=" + shotPlan.ShotCount +
                " clock=" + (ranged ? "AttackShot+arrow" : "AttackShot"));
        _remoteHits[attackerId] = new RemoteMeleeHit
        {
            AttackerId = attackerId,
            Attacker = attacker,
            Target = target,
            NextShotIndex = 0,
            HitCount = hitCount,
            ShotPlan = shotPlan,
            Packet = packet,
            BookedFrame = Time.frameCount,
            Ranged = ranged
        };
        BookDeferredHpRows(_remoteHits[attackerId]);
    }
}
