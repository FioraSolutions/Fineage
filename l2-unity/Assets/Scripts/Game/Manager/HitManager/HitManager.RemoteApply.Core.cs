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

    /// <summary>Shows every row of <paramref name="pending"/> not yet shown. The swing is no longer booked.</summary>
    void PresentAllRows(RemoteMeleeHit pending, string reason)
    {
        if (pending == null || pending.Attacker == null)
            return;
        int total = pending.HitCount > 0 ? pending.HitCount : AttackHitPresentation.CountHits(pending.Packet);
        if (CombatTrace.Enabled && pending.NextHitIndex < total)
            CombatTrace.Write("hit.flush",
                "atk=" + pending.AttackerId + " reason=" + reason + " ranged=" + pending.Ranged +
                " remaining=" + (total - pending.NextHitIndex));

        while (pending.NextHitIndex < total)
        {
            if (!PresentOnePacketHit(pending))
                break;
        }
    }

    bool PresentOnePacketHit(RemoteMeleeHit pending)
    {
        Entity attacker = pending.Attacker;
        AttackDto packet = pending.Packet;
        int hitIndex = pending.NextHitIndex;
        pending.NextHitIndex++;

        Hit row = AttackHitPresentation.ResolveHit(packet, hitIndex);
        Entity target = ResolveAttackHitTarget(pending.Target, row);
        bool presented = TryPresentMeleeHitFromAttackPacket(attacker, target, packet, hitIndex, playColliderImpactFx: true);
        // #2457: the row is shown now, so the target's held StatusUpdate HP is applied with it.
        if (IsDamagingRow(row))
            DeferredTargetHp.OnRowPresented(RowTargetId(pending, row));
        return presented;
    }
}

public partial class HitManager
{
    static bool IsDamagingRow(Hit row) => row != null && row.Damage > 0 && !row.isMiss();

    static int RowTargetId(RemoteMeleeHit pending, Hit row)
    {
        if (row != null && row.TargetId > 0)
            return row.TargetId;
        if (pending.Target != null && pending.Target.Identity != null)
            return pending.Target.Identity.Id;
        return pending.Packet != null ? pending.Packet.TargetId : 0;
    }

    /// <summary>#2457: books the damaging rows of a swing against their targets for the deferred HP.</summary>
    void BookDeferredHpRows(RemoteMeleeHit pending)
    {
        if (pending == null || pending.Packet == null)
            return;
        int total = pending.HitCount > 0 ? pending.HitCount : AttackHitPresentation.CountHits(pending.Packet);
        for (int i = pending.NextHitIndex; i < total; i++)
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
        int total = pending.HitCount > 0 ? pending.HitCount : AttackHitPresentation.CountHits(pending.Packet);
        for (int i = pending.NextHitIndex; i < total; i++)
        {
            Hit row = AttackHitPresentation.ResolveHit(pending.Packet, i);
            if (IsDamagingRow(row))
                DeferredTargetHp.ReleaseSwing(RowTargetId(pending, row), 1);
        }
    }
}
