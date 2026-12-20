using UnityEngine;

public partial class HitManager
{
    /// <summary>
    /// One row of the Attack hit list: label, soulshot, audio, optional impact FX, target reaction.
    /// Every row of the packet uses this path, at that row's hit time.
    /// </summary>
    bool TryPresentMeleeHitFromAttackPacket(
        Entity attacker,
        Entity target,
        AttackDto packet,
        int hitIndex,
        bool playColliderImpactFx)
    {
        if (attacker == null || packet == null)
            return false;

        Hit hit = AttackHitPresentation.ResolveHit(packet, hitIndex);
        if (hit == null)
        {
            Debug.LogError(
                "[Attack] missing hit row index=" + hitIndex +
                " attackerId=" + (attacker.Identity != null ? attacker.Identity.Id.ToString() : "0"));
            return false;
        }

        if (attacker is PlayerEntity player)
            player.SetSelfHit(hit);

        if (target == null)
            target = ResolveEntityFromWorld(hit.TargetId);
        if (target == null)
            target = ResolveEntityFromWorld(packet.TargetId);

        int hitCount = AttackHitPresentation.CountHits(packet);
        AttackHitCue cue = AttackHitWireRows.CueFor(hit, hitIndex, hitCount > 0 ? hitCount : 1);
        CombatDiagHooks.OnHitShown(attacker, target, hit, hitIndex, hitCount, "attackshot");
        if (CombatTrace.Enabled)
            CombatTrace.Write("hit.shown",
                "atk=" + (attacker.Identity != null ? attacker.Identity.Id : 0) +
                " tgt=" + (target != null && target.Identity != null ? target.Identity.Id : hit.TargetId) +
                " index=" + hitIndex + "/" + hitCount + " dmg=" + hit.Damage + " miss=" + hit.isMiss() +
                " crit=" + hit.isCrit() + " label=" + cue.Label + " via=attackshot" +
                " local=" + (attacker is PlayerEntity));
        if (string.IsNullOrEmpty(cue.Label))
        {
            Debug.LogError(
                "[Attack] missing hit label index=" + hitIndex +
                " attackerId=" + (attacker.Identity != null ? attacker.Identity.Id.ToString() : "0"));
        }
        else if (target != null)
            AttackHitLabel.Show(target, cue);
        else
        {
            Debug.LogError(
                "[Attack] hit text missing target id=" + hit.TargetId +
                " index=" + hitIndex);
        }

        // [agent 1] A missed swing does not use up the charge (Mobius keeps the soulshot on a miss and the row only
        // carries the USESS bit because the swing was charged). No consume flash, no charge change on a miss row.
        if (MeleeHitClockRules.MissRowTouchesSoulshot(hit.isMiss()))
        {
            if (hit.hasSoulshot())
            {
                attacker.IsSoulshotCharged = true;
                WeaponChargePresentation.PlayMeleeSoulshotConsume(attacker);
                CombatDiagHooks.OnHitFeedback(
                    attacker,
                    target != null && target.Identity != null ? target.Identity.Id : hit.TargetId,
                    soulshotFx: true,
                    impactFx: playColliderImpactFx,
                    cueKind: "SoulshotConsume");
            }
            else
                attacker.IsSoulshotCharged = false;
        }

        CombatHitFlags flags = CombatPipelineRuntime.FlagsOf(hit);
        int attackerId = CombatPipelineRuntime.IdOf(attacker);
        int targetId = target != null ? CombatPipelineRuntime.IdOf(target) : hit.TargetId;
        if (hit.isMiss())
        {
            CombatPipelineRuntime.Pipeline.OnHit(attacker, attackerId, target, targetId, hitIndex, flags, 0);
            CombatDiagHooks.OnHitFeedback(attacker, targetId, soulshotFx: false, impactFx: false, cueKind: "Miss");
            return true;
        }

        if (target == null || target == attacker)
            return true;

        target.SetDamage(hit.Damage);

        if (playColliderImpactFx)
        {
            Vector3 hitPoint = ResolveTargetImpactCenter(target);
            HandleHitCollider(attacker, attacker.transform, target, hitPoint, Vector3.zero, hit.isShielded());
        }

        // The one hit path: reaction animation plus every sound the row's flags call for, once per row.
        CombatPipelineRuntime.Pipeline.OnHit(attacker, attackerId, target, targetId, hitIndex, flags, hit.Damage);
        CombatDiagHooks.OnHitFeedback(
            attacker,
            targetId,
            soulshotFx: hit.hasSoulshot(),
            impactFx: playColliderImpactFx,
            cueKind: "OnHit");
        if (CombatTrace.Enabled)
            CombatTrace.Write("hit.fx",
                "atk=" + (attacker.Identity != null ? attacker.Identity.Id : 0) +
                " tgt=" + (target.Identity != null ? target.Identity.Id : 0) + " impactFx=" + playColliderImpactFx +
                " crit=" + hit.isCrit() + " reaction=True sinceDieMs=" + CombatTrace.SinceDieMs(target.Identity != null ? target.Identity.Id : 0));
        return true;
    }
}