using UnityEngine;

public partial class HitManager
{
    /// <summary>
    /// One row of the Attack hit list: optional attacker FX (once per shot), soulshot, audio, impact FX, target reaction.
    /// </summary>
    bool TryPresentMeleeHitFromAttackPacket(
        Entity attacker,
        Entity target,
        AttackDto packet,
        int hitIndex,
        bool playColliderImpactFx,
        bool playAttackerEffects)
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

        int primaryTargetId = packet.TargetId;
        target = ResolveAttackHitTarget(target, hit, primaryTargetId);

        int hitCount = AttackHitPresentation.CountHits(packet);
        CombatDiagHooks.OnHitShown(attacker, target, hit, hitIndex, hitCount, "attackshot");
        if (CombatTrace.Enabled)
            CombatTrace.Write("hit.shown",
                "atk=" + (attacker.Identity != null ? attacker.Identity.Id : 0) +
                " tgt=" + (target != null && target.Identity != null ? target.Identity.Id : AttackHitTargetResolve.EffectiveTargetId(hit, primaryTargetId)) +
                " index=" + hitIndex + "/" + hitCount + " dmg=" + hit.Damage + " miss=" + hit.isMiss() +
                " crit=" + hit.isCrit() + " via=attackshot" +
                " local=" + (attacker is PlayerEntity));
        if (target == null)
        {
            if (CombatTrace.Enabled)
                CombatTrace.Write("hit.attack.target-gone",
                    "atk=" + (attacker.Identity != null ? attacker.Identity.Id : 0) +
                    " tgt=" + AttackHitTargetResolve.EffectiveTargetId(hit, primaryTargetId) +
                    " index=" + hitIndex);
        }

        if (playAttackerEffects && attacker is PlayerEntity player)
            player.SetSelfHit(hit);

        // [agent 1] A missed swing does not use up the charge (Mobius keeps the soulshot on a miss and the row only
        // carries the USESS bit because the swing was charged). No consume flash, no charge change on a miss row.
        if (playAttackerEffects && MeleeHitClockRules.MissRowTouchesSoulshot(hit.isMiss()))
        {
            if (hit.hasSoulshot())
            {
                attacker.IsSoulshotCharged = true;
                WeaponChargePresentation.PlayMeleeSoulshotConsume(attacker);
                CombatDiagHooks.OnHitFeedback(
                    attacker,
                    target != null && target.Identity != null ? target.Identity.Id : AttackHitTargetResolve.EffectiveTargetId(hit, primaryTargetId),
                    soulshotFx: true,
                    impactFx: playColliderImpactFx,
                    cueKind: "SoulshotConsume");
            }
            else
                attacker.IsSoulshotCharged = false;
        }

        CombatHitFlags flags = CombatPipelineRuntime.FlagsOf(hit);
        int attackerId = CombatPipelineRuntime.IdOf(attacker);
        int targetId = target != null ? CombatPipelineRuntime.IdOf(target) : AttackHitTargetResolve.EffectiveTargetId(hit, primaryTargetId);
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
            HandleHitCollider(attacker, attacker.transform, target, hitPoint, Vector3.zero, hit.isShielded(), hit.hasSoulshot());
        }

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