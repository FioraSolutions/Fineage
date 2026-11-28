using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

public partial class HitManager
{
    public void ArmRemoteMeleeHit(Entity attacker, Entity target, AttackDto dto)
    {
        Hit hit = dto != null ? AttackHitPresentation.ResolveHit(dto, 0) : null;
        ArmRemoteMeleeHit(
            attacker,
            target,
            miss: hit != null && hit.isMiss(),
            soulshot: hit != null && hit.hasSoulshot(),
            hitTimeMs: 0,
            packet: dto);
    }

    public void ArmRemoteMeleeHit(Entity attacker, Entity target, MagicSkillUseDto magic)
    {
        if (target == null || target == attacker)
            return;

        // Only true soulshot charge may arm the melee SS impact; spiritshot is weapon-only.
        ArmRemoteMeleeHit(
            attacker,
            target,
            miss: false,
            soulshot: attacker != null && attacker.IsSoulshotCharged && !attacker.IsSpiritshotCharged,
            hitTimeMs: magic != null ? magic.HitTime : 0);
    }

    void ArmRemoteMeleeHit(
        Entity attacker,
        Entity target,
        bool miss,
        bool soulshot,
        int hitTimeMs,
        AttackDto packet = null)
    {
        int hitCount = AttackHitPresentation.CountHits(packet);
        if (attacker == null || attacker is PlayerEntity)
            return;
        if (target == null && hitCount == 0)
            return;
        if (!(attacker is MonsterEntity) && !(attacker is UserEntity))
            return;
        if (attacker.Identity == null)
            return;

        if (packet != null && hitCount > 0)
        {
            SchedulePacketHits(attacker, target, packet);
            return;
        }

        if (miss && hitCount <= 1)
            return;

        // A bow skill (MagicSkillUse, no Attack hit list) is still the skill clip's own arrow (StartShoot); its
        // soulshot charge is shown by that arrow's impact FX. Physical bow attacks are booked above like melee.
        if (IsBowWeapon(attacker))
        {
            DropRemoteMeleeHit(attacker.Identity.Id);
            if (soulshot)
                attacker.IsSoulshotCharged = true;
            return;
        }

        // [agent 1] A Magic skill with no Attack hit list books nothing: its damage is presented by the skill path.
        // The old code armed a pending row with no packet here; the tick dropped it unseen (CountHits(null) == 0).
        FlushRemoteMeleeHit(attacker);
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

        FlushRemoteMeleeHit(attacker);

        // New swing (melee or bow): the attacker's swing sounds re-arm and the packet's damage is booked, so the matching
        // StatusUpdate HP drop is not presented a second time as damage over time.
        CombatPipelineRuntime.OnAttackPacket(attacker, packet);

        int attackerId = attacker.Identity.Id;
        bool ranged = IsBowWeapon(attacker);
        if (CombatTrace.Enabled)
            CombatTrace.Write("hit.scheduled",
                "atk=" + attackerId + " tgt=" + packet.TargetId + " hits=" + hitCount +
                " clock=" + (ranged ? "AttackShot+arrow" : "AttackShot"));
        _remoteHits[attackerId] = new RemoteMeleeHit
        {
            AttackerId = attackerId,
            Attacker = attacker,
            Target = target,
            NextHitIndex = 0,
            HitCount = hitCount,
            Packet = packet,
            BookedFrame = Time.frameCount,
            Ranged = ranged
        };
    }
}
