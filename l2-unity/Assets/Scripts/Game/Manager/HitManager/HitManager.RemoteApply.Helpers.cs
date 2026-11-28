using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

public partial class HitManager
{
    /// <summary>
    /// [agent 1] Official melee / monster hit time is AnimNotify_AttackShot on the playing clip.
    /// The Attack packet still books damage at schedule time; the 50% cycle timer is only a
    /// fallback if this notify is missed. OnHit is once per swing+row, so a later timer is a no-op.
    /// </summary>
    public void PresentHitAtAttackShot(Entity attacker)
    {
        if (attacker == null || attacker.Identity == null)
            return;
        int attackerId = attacker.Identity.Id;
        RemoteMeleeHit pending;
        if (!_remoteHits.TryGetValue(attackerId, out pending) || pending == null)
            return;
        if (pending.Packet == null || AttackHitPresentation.CountHits(pending.Packet) <= 0)
            return;
        if (pending.NextHitIndex >= (pending.HitCount > 0 ? pending.HitCount : AttackHitPresentation.CountHits(pending.Packet)))
            return;
        if (!PresentOnePacketHit(pending))
        {
            DropRemoteMeleeHit(attackerId);
            return;
        }
        int total = pending.HitCount > 0 ? pending.HitCount : AttackHitPresentation.CountHits(pending.Packet);
        if (pending.NextHitIndex >= total)
        {
            UnbindRemoteMeleeHit(pending);
            _remoteHits.Remove(attackerId);
        }
    }

    public void FlushRemoteMeleeHit(Entity attacker)
    {
        if (attacker == null || attacker.Identity == null)
            return;
        PresentScheduledHits(attacker.Identity.Id, forceAll: true);
    }

    void DropRemoteMeleeHit(int attackerId)
    {
        RemoteMeleeHit pending;
        if (!_remoteHits.TryGetValue(attackerId, out pending))
            return;
        UnbindRemoteMeleeHit(pending);
        _remoteHits.Remove(attackerId);
    }

    void ClearRemoteMeleeHits()
    {
        _remoteHitScratch.Clear();
        foreach (KeyValuePair<int, RemoteMeleeHit> kv in _remoteHits)
            _remoteHitScratch.Add(kv.Key);
        for (int i = 0; i < _remoteHitScratch.Count; i++)
            DropRemoteMeleeHit(_remoteHitScratch[i]);
        _remoteHitScratch.Clear();
    }

    static void UnbindRemoteMeleeHit(RemoteMeleeHit pending)
    {
        if (pending == null || pending.Events == null)
            return;
        if (pending.OnShot != null)
            pending.Events.OnAnimationAttackShot -= pending.OnShot;
        pending.Events = null;
        pending.OnShot = null;
    }

    static bool IsBowWeapon(Entity attacker) => CombatStyleEntity.IsRanged(attacker);

    Entity ResolveAttackHitTarget(Entity fallback, Hit hit)
    {
        if (hit == null)
            return fallback;
        Entity resolved = ResolveEntityFromWorld(hit.TargetId);
        if (resolved != null)
            return resolved;
        if (fallback != null && fallback.Identity != null && fallback.Identity.Id == hit.TargetId)
            return fallback;
        return fallback;
    }

    static float ResolveRemoteHitDelay(Entity attacker)
    {
        float pAtk = 333f;
        if (attacker != null && attacker.Stats != null)
        {
            if (attacker.Stats.PAtkRealSpeed > 1f)
                pAtk = attacker.Stats.PAtkRealSpeed;
            else if (attacker.Stats.PAtkSpd > 1)
                pAtk = attacker.Stats.PAtkSpd;
            else if (attacker.Stats.BasePAtkSpeed > 1f)
                pAtk = attacker.Stats.BasePAtkSpeed;
        }

        float cycleSec = TimeUtils.ConvertMsToSec(CalcBaseParam.CalculateTimeL2j(pAtk));
        return Mathf.Clamp(cycleSec * 0.75f, 0.12f, 1.5f);
    }
}
