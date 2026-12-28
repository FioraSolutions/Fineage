using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

public partial class HitManager
{
    /// <summary>
    /// [agent 1] No timer. A booked swing waits for its clip's AnimNotify_AttackShot. Only two things release it here:
    /// the attacker is gone / dead (dropped), or nothing can ever fire the notify because the attacker is not
    /// rendered, its animator is off, or it has no <see cref="AnimNotifyPlayback"/> (shown now, the latter logged).
    /// </summary>
    void TickRemoteMeleeHits()
    {
        DeferredTargetHp.Tick(Time.unscaledTime);
        if (_remoteHits.Count == 0)
            return;

        _remoteHitScratch.Clear();
        foreach (KeyValuePair<int, RemoteMeleeHit> kv in _remoteHits)
        {
            RemoteMeleeHit pending = kv.Value;
            if (pending == null || pending.Attacker == null || pending.Attacker.IsDead())
            {
                _remoteHitScratch.Add(kv.Key);
                continue;
            }

            if (!pending.PlaybackLookedUp)
            {
                pending.PlaybackLookedUp = true;
                pending.Playback = pending.Attacker.GetComponentInChildren<AnimNotifyPlayback>(true);
                if (pending.Playback == null)
                    UnityEngine.Debug.LogError(
                        "[Attack] attacker has no AnimNotifyPlayback, its AttackShot can never fire; showing the hit now. attackerId="
                        + pending.AttackerId);
            }

            if (pending.Playback == null || !pending.Playback.RenderedForAudio)
                _remoteHitScratch.Add(kv.Key);
        }

        for (int i = 0; i < _remoteHitScratch.Count; i++)
        {
            int id = _remoteHitScratch[i];
            RemoteMeleeHit pending;
            if (!_remoteHits.TryGetValue(id, out pending) || pending == null)
                continue;
            if (pending.Attacker == null || pending.Attacker.IsDead())
            {
                DropRemoteMeleeHit(id);
                continue;
            }

            PresentRemainingHits(id, pending.Playback == null ? "no-playback" : "not-rendered", null);
        }
    }

    /// <summary>Presents every row not yet shown, then forgets the swing.</summary>
    void PresentRemainingHits(int attackerId, string reason, string clipId)
    {
        RemoteMeleeHit pending;
        if (!_remoteHits.TryGetValue(attackerId, out pending) || pending == null)
            return;

        Entity attacker = pending.Attacker;
        if (attacker == null)
        {
            DropRemoteMeleeHit(attackerId);
            return;
        }

        _remoteHits.Remove(attackerId);
        PresentAllRows(pending, reason + (clipId != null ? " clip=" + clipId : ""));
    }

    /// <summary>Shows every shot of <paramref name="pending"/> not yet shown. The swing is no longer booked.</summary>
    void PresentAllRows(RemoteMeleeHit pending, string reason)
    {
        if (pending == null || pending.Attacker == null)
            return;
        int shotCount = pending.ShotPlan.ShotCount > 0 ? pending.ShotPlan.ShotCount : 1;
        if (CombatTrace.Enabled && pending.NextShotIndex < shotCount)
            CombatTrace.Write("hit.flush",
                "atk=" + pending.AttackerId + " reason=" + reason + " ranged=" + pending.Ranged +
                " remainingShots=" + (shotCount - pending.NextShotIndex));

        while (pending.NextShotIndex < shotCount)
        {
            if (!PresentOneShot(pending))
                break;
        }
    }

    /// <summary>Every victim row of the current shot index, with attacker FX only on the shot's lead row.</summary>
    bool PresentOneShot(RemoteMeleeHit pending)
    {
        Entity attacker = pending.Attacker;
        AttackDto packet = pending.Packet;
        if (attacker == null || packet == null)
            return false;

        AttackHitShotPlan plan = pending.ShotPlan;
        int shot = pending.NextShotIndex;
        int hitCount = AttackHitPresentation.CountHits(packet);
        int leadRow = AttackHitPresentation.LeadRowIndexForAttackerEffects(plan, packet, shot);
        if (leadRow < 0)
        {
            pending.NextShotIndex++;
            return false;
        }

        bool any = false;
        for (int rowIndex = 0; rowIndex < hitCount; rowIndex++)
        {
            if (rowIndex >= plan.RowShotIndex.Length || plan.RowShotIndex[rowIndex] != shot)
                continue;

            Hit row = AttackHitPresentation.ResolveHit(packet, rowIndex);
            Entity target = ResolveAttackHitTarget(pending.Target, row, packet.TargetId);
            bool playAttacker = rowIndex == leadRow;
            TryPresentMeleeHitFromAttackPacket(
                attacker,
                target,
                packet,
                rowIndex,
                playColliderImpactFx: true,
                playAttackerEffects: playAttacker);

            if (IsDamagingRow(row))
                DeferredTargetHp.OnRowPresented(RowTargetId(pending, row));

            any = true;
        }

        pending.NextShotIndex++;
        return any;
    }
}

public partial class HitManager
{
    static bool IsDamagingRow(Hit row) => row != null && row.Damage > 0 && !row.isMiss();

    static int RowTargetId(RemoteMeleeHit pending, Hit row)
    {
        int primary = pending.Packet != null ? pending.Packet.TargetId : 0;
        return AttackHitTargetResolve.EffectiveTargetId(row, primary);
    }

    /// <summary>#2457: books the damaging rows of a swing against their targets for the deferred HP.</summary>
    void BookDeferredHpRows(RemoteMeleeHit pending)
    {
        if (pending == null || pending.Packet == null)
            return;
        int total = pending.HitCount > 0 ? pending.HitCount : AttackHitPresentation.CountHits(pending.Packet);
        for (int i = 0; i < total; i++)
        {
            Hit row = AttackHitPresentation.ResolveHit(pending.Packet, i);
            if (IsDamagingRow(row))
                DeferredTargetHp.BookRows(RowTargetId(pending, row), 1);
        }
    }

    /// <summary>#2457: a swing that ends without presenting its remaining rows releases their targets' held HP.</summary>
    void ReleaseDeferredHpOfSwing(RemoteMeleeHit pending)
    {
        if (pending == null || pending.Packet == null)
            return;

        AttackHitShotPlan plan = pending.ShotPlan;
        int shotCount = plan.ShotCount > 0 ? plan.ShotCount : 1;
        int total = pending.HitCount > 0 ? pending.HitCount : AttackHitPresentation.CountHits(pending.Packet);
        for (int shot = pending.NextShotIndex; shot < shotCount; shot++)
        {
            for (int i = 0; i < total; i++)
            {
                if (i >= plan.RowShotIndex.Length || plan.RowShotIndex[i] != shot)
                    continue;
                Hit row = AttackHitPresentation.ResolveHit(pending.Packet, i);
                if (IsDamagingRow(row))
                    DeferredTargetHp.ReleaseSwing(RowTargetId(pending, row), 1);
            }
        }
    }
}