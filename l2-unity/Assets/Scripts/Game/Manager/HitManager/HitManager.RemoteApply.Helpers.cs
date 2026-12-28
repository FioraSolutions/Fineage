using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

public partial class HitManager
{
    /// <summary>
    /// [agent 1] Official melee / monster hit time is AnimNotify_AttackShot on the playing clip
    /// (Engine.u/AnimNotify_AttackShot.uc: TargetIndex, no sound). The Attack packet books damage at schedule time;
    /// each AttackShot presents every row sharing that shot index. A dual swing authors two shots; polearm splash one.
    /// A bow swing's AttackShot releases the arrow instead; every row of the packet rides on it and is shown on arrival.
    /// </summary>
    public void PresentHitAtAttackShot(Entity attacker)
    {
        if (attacker == null || attacker.Identity == null)
            return;
        int attackerId = attacker.Identity.Id;
        RemoteMeleeHit pending;
        if (!_remoteHits.TryGetValue(attackerId, out pending) || pending == null)
            return;
        if (pending.Packet == null && pending.SkillId > 0)
        {
            FireSkillShotBeforeRows(pending);
            return;
        }
        int shotCount = pending.ShotPlan.ShotCount > 0 ? pending.ShotPlan.ShotCount : 1;
        if (pending.Packet == null || pending.NextShotIndex >= shotCount)
            return;
        if (pending.Ranged)
        {
            _remoteHits.Remove(attackerId);
            if (!ReleaseBookedArrow(pending))
                PresentAllRows(pending, "arrow-not-released");
            return;
        }

        string shotClip = pending.Playback != null
            ? (!string.IsNullOrEmpty(pending.Playback.BoundSequence) ? pending.Playback.BoundSequence : pending.Playback.name)
            : null;
        CombatDiagHooks.OnAttackShot(
            attacker,
            pending.NextShotIndex,
            shotClip);

        if (!PresentOneShot(pending))
        {
            DropRemoteMeleeHit(attackerId);
            return;
        }
        if (pending.NextShotIndex >= shotCount)
            _remoteHits.Remove(attackerId);
    }

    /// <summary>
    /// The attack clip changed before its AnimNotify_AttackShot (run, death, or another swing): show or drop the booked
    /// rows without treating it as a data error.
    /// </summary>
    public void OnAttackClipInterrupted(
        Entity attacker,
        string clipId,
        string nextClipName,
        float lastNormalized,
        float shotNormalized,
        int bookedBeforeFrame,
        bool attackerDead,
        bool attackerMoving)
    {
        if (attacker == null || attacker.Identity == null)
            return;
        int attackerId = attacker.Identity.Id;
        RemoteMeleeHit pending;
        if (!_remoteHits.TryGetValue(attackerId, out pending) || pending == null)
            return;

        if (attacker.IsDead())
        {
            DropRemoteMeleeHit(attackerId);
            return;
        }

        if (pending.BookedFrame >= bookedBeforeFrame)
            return;

        if (CombatTrace.Enabled)
        {
            CombatTrace.Write(
                "hit.interrupted",
                "atk=" + attackerId + " clip=" + clipId + " next=\"" + nextClipName + "\" norm=" + lastNormalized.ToString("G4")
                + " shot=" + shotNormalized.ToString("G4") + " dead=" + attackerDead + " moving=" + attackerMoving);
        }

        PresentRemainingHits(attackerId, "interrupted", clipId);
    }

    /// <summary>
    /// [agent 1] The playing attack clip has NO AnimNotify_AttackShot row, or it ended without firing one: the
    /// booked rows are shown now and the clip id is logged as an error (data to fix), not hidden behind a timer.
    /// </summary>
    /// <param name="clipHasNoShotRow">
    /// True when the clip's notify rows hold no AttackShot at all (anim-sequence-notifies.tsv: SpAtk06_Hand of every race,
    /// Fighter SpAtk07/08/11, MDarkElf SpAtk07/11_Dual, Orc Hand SpAtk07-17). A physical-skill swing on such a clip is not
    /// an error: its authored clock is the server's skill hit time (Mobius Skill.getHitTime, the MagicSkillLaunched at
    /// onMagicHitTimer), which shows the rows when they arrive.
    /// </param>
    public void PresentHitsWithoutAttackShot(Entity attacker, string clipId, string detail, int bookedBeforeFrame, bool clipHasNoShotRow)
    {
        if (attacker == null || attacker.Identity == null)
            return;
        int attackerId = attacker.Identity.Id;
        RemoteMeleeHit pending;
        // A swing booked after the clip changed belongs to the NEW clip, not the one that just ended.
        if (!_remoteHits.TryGetValue(attackerId, out pending) || pending == null || pending.BookedFrame >= bookedBeforeFrame)
            return;
        if (clipHasNoShotRow && pending.Packet == null && pending.SkillId > 0)
        {
            _remoteHits.Remove(attackerId);
            if (CombatTrace.Enabled)
                CombatTrace.Write("hit.skill.noshot",
                    "atk=" + attackerId + " skill=" + pending.SkillId + " clip=" + clipId + " clock=server-hit-time");
            return;
        }
        UnityEngine.Debug.LogError(
            "[Attack] " + detail + " clip=\"" + clipId + "\" attackerId=" + attackerId
            + "; booked hit rows are shown now.");
        PresentRemainingHits(attackerId, "no-attackshot", clipId);
    }

    /// <summary>Shows the rows of a swing booked before <paramref name="bookedBeforeFrame"/> (a finished clip's leftovers).</summary>
    public void FlushRemoteMeleeHitBookedBefore(Entity attacker, int bookedBeforeFrame)
    {
        if (attacker == null || attacker.Identity == null)
            return;
        int attackerId = attacker.Identity.Id;
        RemoteMeleeHit pending;
        if (!_remoteHits.TryGetValue(attackerId, out pending) || pending == null || pending.BookedFrame >= bookedBeforeFrame)
            return;
        PresentRemainingHits(attackerId, "clip-ended", null);
    }

    public void FlushRemoteMeleeHit(Entity attacker)
    {
        if (attacker == null || attacker.Identity == null)
            return;
        PresentRemainingHits(attacker.Identity.Id, "replaced", null);
    }

    void DropRemoteMeleeHit(int attackerId)
    {
        RemoteMeleeHit pending;
        if (!_remoteHits.TryGetValue(attackerId, out pending))
            return;
        _remoteHits.Remove(attackerId);
        ReleaseDeferredHpOfSwing(pending);
    }

    void ClearRemoteMeleeHits()
    {
        _remoteHitScratch.Clear();
        foreach (KeyValuePair<int, RemoteMeleeHit> kv in _remoteHits)
            _remoteHitScratch.Add(kv.Key);
        for (int i = 0; i < _remoteHitScratch.Count; i++)
            DropRemoteMeleeHit(_remoteHitScratch[i]);
        _remoteHitScratch.Clear();
        _skillAwaitingRows.Clear();
        DeferredTargetHp.ClearAll();
    }

    static bool IsBowWeapon(Entity attacker) => CombatStyleEntity.IsRanged(attacker);

    Entity ResolveAttackHitTarget(Entity primaryEntity, Hit hit, int primaryTargetId)
    {
        if (hit == null)
            return primaryEntity;
        int targetId = AttackHitTargetResolve.EffectiveTargetId(hit, primaryTargetId);
        Entity resolved = ResolveEntityFromWorld(targetId);
        if (resolved != null)
            return resolved;
        if (primaryEntity != null && primaryEntity.Identity != null && primaryEntity.Identity.Id == targetId)
            return primaryEntity;
        return null;
    }
}