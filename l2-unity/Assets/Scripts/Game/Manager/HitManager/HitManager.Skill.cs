using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [agent 1] Physical skills (Power Strike, Mortal Blow, Lethal Blow, Power Shot, Double Shot, …) on the same
/// data-driven pipeline as the auto-attack. MagicSkillUse books the swing; the skill clip's AnimNotify_AttackPreShot /
/// AttackShot rows (anim-sequence-notifies.tsv, every race/sex package) nock and release the arrow or mark the melee
/// contact; the server's rolled rows arrive on MagicSkillLaunched at hit time (Mobius Creature.onMagicHitTimer) and are
/// shown at the later of the two, through the same CombatEventPipeline.OnHit path as an Attack row (labels, soulshot,
/// impact FX, weapon/defense sounds, voice).
/// </summary>
public partial class HitManager
{
    // Skill swings booked at MagicSkillUse whose MagicSkillLaunched rows have not arrived yet, by attacker object id.
    readonly Dictionary<int, RemoteMeleeHit> _skillAwaitingRows = new Dictionary<int, RemoteMeleeHit>();

    /// <summary>MagicSkillUse of a physical skill on a target: the caster's skill clip is the swing.</summary>
    /// <summary>
    /// Presents skill hit rows at the unified <see cref="SkillDamageGate"/> delivery moment. Does not book a skill swing on
    /// <see cref="BeginSkillSwing"/>; animation contact is signaled separately through <see cref="SkillCastPipeline"/>.
    /// </summary>
    public void DeliverSkillCastRows(Entity attacker, int skillId, Hit[] rows, SkillDeliveryPlan delivery)
    {
        if (attacker == null || attacker.Identity == null || rows == null || rows.Length == 0)
            return;
        if (skillId <= 0)
            throw new ArgumentException("[Skill] gated skill delivery with no skill id attackerId=" + attacker.Identity.Id, nameof(skillId));

        AttackDto packet = BuildSkillHitPacket(attacker.Identity.Id, rows);
        CombatPipelineRuntime.OnAttackPacket(attacker, packet);

        if (delivery.Shape == SkillDeliveryShape.ServerImpact || delivery.Shape == SkillDeliveryShape.Instant)
        {
            PresentSpellRows(attacker, skillId, rows);
            return;
        }

        Entity target = ResolveEntityFromWorld(rows[0].TargetId);
        if (target == null)
            target = ResolveAttackHitTarget(null, rows[0]);
        var swing = new RemoteMeleeHit
        {
            AttackerId = attacker.Identity.Id,
            Attacker = attacker,
            Target = target,
            SkillId = skillId,
            BookedFrame = Time.frameCount,
            Packet = packet,
            HitCount = rows.Length,
            Ranged = IsBowWeapon(attacker),
        };
        BookDeferredHpRows(swing);
        PresentAllRows(swing, "skill-cast-gate");
    }

    public void BeginSkillSwing(Entity attacker, Entity target, int skillId)
    {
        if (attacker == null || attacker.Identity == null || target == null || target == attacker)
            return;
        if (skillId <= 0)
            throw new ArgumentException("[Skill] physical skill swing with no skill id attackerId=" + attacker.Identity.Id, nameof(skillId));

        FlushRemoteMeleeHit(attacker);
        int attackerId = attacker.Identity.Id;
        var swing = new RemoteMeleeHit
        {
            AttackerId = attackerId,
            Attacker = attacker,
            Target = target,
            SkillId = skillId,
            BookedFrame = Time.frameCount,
            Ranged = IsBowWeapon(attacker)
        };
        _remoteHits[attackerId] = swing;
        _skillAwaitingRows[attackerId] = swing;
        if (CombatTrace.Enabled)
            CombatTrace.Write("hit.skill.swing",
                "atk=" + attackerId + " tgt=" + (target.Identity != null ? target.Identity.Id : 0) +
                " skill=" + skillId + " ranged=" + swing.Ranged);
    }

    /// <summary>MagicSkillCanceled: the cast never reaches hit time, no rows will come.</summary>
    public void CancelSkillSwing(Entity attacker)
    {
        if (attacker == null || attacker.Identity == null)
            return;
        int attackerId = attacker.Identity.Id;
        RemoteMeleeHit swing;
        if (!_skillAwaitingRows.TryGetValue(attackerId, out swing))
            return;
        _skillAwaitingRows.Remove(attackerId);
        RemoteMeleeHit booked;
        if (_remoteHits.TryGetValue(attackerId, out booked) && booked == swing)
            _remoteHits.Remove(attackerId);
        ReleaseDeferredHpOfSwing(swing);
        if (CombatTrace.Enabled)
            CombatTrace.Write("hit.skill.cancel", "atk=" + attackerId + " skill=" + (swing != null ? swing.SkillId : 0));
    }

    /// <summary>
    /// MagicSkillLaunched with the server's rolled rows (damage, miss / crit / shield / soulshot flags). The damage is
    /// booked with the pipeline (so the matching StatusUpdate HP drop is not shown twice), then the rows are shown at
    /// the swing's contact: already-fired AttackShots and an arrow that already arrived release them now.
    /// </summary>
    public void ApplySkillHitRows(Entity attacker, int skillId, Hit[] rows)
    {
        if (attacker == null || attacker.Identity == null || rows == null || rows.Length == 0)
            return;
        int attackerId = attacker.Identity.Id;
        AttackDto packet = BuildSkillHitPacket(attackerId, rows);
        CombatPipelineRuntime.OnAttackPacket(attacker, packet);

        RemoteMeleeHit swing;
        if (!_skillAwaitingRows.TryGetValue(attackerId, out swing) || swing == null || swing.SkillId != skillId)
        {
            // No skill clip is swinging for these rows: a damage spell. Its rows land at the server hit time (Mobius
            // onMagicHitTimer) as a spell hit: label, reaction, damage voice, never a weapon strike.
            PresentSpellRows(attacker, skillId, rows);
            return;
        }

        _skillAwaitingRows.Remove(attackerId);
        swing.Packet = packet;
        swing.HitCount = rows.Length;
        BookDeferredHpRows(swing);
        RemoteMeleeHit booked;
        bool stillBooked = _remoteHits.TryGetValue(attackerId, out booked) && booked == swing;
        if (CombatTrace.Enabled)
            CombatTrace.Write("hit.skill.rows",
                "atk=" + attackerId + " skill=" + skillId + " rows=" + rows.Length + " ranged=" + swing.Ranged +
                " shots=" + swing.ShotsFired + " arrow=" + (swing.ArrowArrived ? "arrived" : swing.ArrowReleased ? "flying" : "none") +
                " booked=" + stillBooked);

        if (swing.Ranged)
        {
            if (swing.ArrowReleased)
            {
                if (stillBooked)
                    _remoteHits.Remove(attackerId);
                // In flight: the rows ride the arrow (TryPresentArrowArrival). Already there: shown now.
                if (swing.ArrowArrived)
                    PresentAllRows(swing, "skill-arrow-arrived");
                return;
            }
            // Not shot yet: the clip's AttackShot releases the arrow with the rows on it (booked bow path).
            if (!stillBooked)
                PresentAllRows(swing, "skill-clip-gone");
            return;
        }

        int due = Math.Min(swing.ShotsFired, swing.HitCount);
        while (swing.NextHitIndex < due)
        {
            if (!PresentOnePacketHit(swing))
                break;
        }

        if (!stillBooked)
        {
            PresentAllRows(swing, "skill-clip-gone");
            return;
        }
        if (swing.NextHitIndex >= swing.HitCount)
            _remoteHits.Remove(attackerId);
    }

    /// <summary>
    /// Damage rows of a spell: the floating label (miss / crit / shield cue), the target's hit reaction and damage voice.
    /// The spell's own impact art and sound are the skill effect's (SkillCastSound.OnMagicSkillLaunched).
    /// </summary>
    void PresentSpellRows(Entity caster, int skillId, Hit[] rows)
    {
        int casterId = CombatPipelineRuntime.IdOf(caster);
        // A row whose target is no longer in the world is a target that despawned (DeleteObject) between the cast and the
        // rows: there is no pawn to show the damage on, so the row has nothing to present and is skipped (traced). A row whose
        // target is present but has no hit label is a data error: collected, and the packet throws once after every other row
        // was presented, so one bad row does not hide the damage of the others.
        var unpresentable = new System.Text.StringBuilder();
        for (int i = 0; i < rows.Length; i++)
        {
            Hit hit = rows[i];
            Entity target = ResolveEntityFromWorld(hit.TargetId);
            AttackHitCue cue = AttackHitWireRows.CueFor(hit, i, rows.Length);
            if (CombatTrace.Enabled)
                CombatTrace.Write("hit.spell",
                    "caster=" + casterId + " skill=" + skillId + " tgt=" + hit.TargetId + " index=" + i + "/" + rows.Length +
                    " dmg=" + hit.Damage + " miss=" + hit.isMiss() + " crit=" + hit.isCrit() + " label=" + cue.Label);
            if (target == null)
            {
                if (CombatTrace.Enabled)
                    CombatTrace.Write("hit.spell.target-gone", "caster=" + casterId + " skill=" + skillId + " tgt=" + hit.TargetId);
                continue;
            }

            if (string.IsNullOrEmpty(cue.Label))
                unpresentable.Append(" [row ").Append(i).Append(": missing hit label targetId=").Append(hit.TargetId).Append(']');
            else
                AttackHitLabel.Show(target, cue);

            CombatHitFlags flags = CombatPipelineRuntime.FlagsOf(hit);
            int targetId = CombatPipelineRuntime.IdOf(target);
            if (hit.isMiss())
            {
                CombatPipelineRuntime.Pipeline.OnSpellHit(caster, casterId, target, targetId, i, flags, 0);
                continue;
            }

            target.SetDamage(hit.Damage);
            CombatPipelineRuntime.Pipeline.OnSpellHit(caster, casterId, target, targetId, i, flags, hit.Damage);
        }

        if (unpresentable.Length > 0)
            throw new InvalidOperationException(
                "[Skill] spell hit rows not presentable skillId=" + skillId + " casterId=" + casterId + ":" + unpresentable);
    }

    /// <summary>AttackShot of a skill clip before the server's rows arrived.</summary>
    void FireSkillShotBeforeRows(RemoteMeleeHit swing)
    {
        if (!swing.Ranged)
        {
            swing.ShotsFired++;
            return;
        }

        if (swing.Target == null || swing.Target.Identity == null)
        {
            LogArrowError(swing.Attacker, 0, "bow skill shot target is gone skillId=" + swing.SkillId);
            return;
        }

        // The first arrow carries the skill's rows; a multi-shot clip's later arrows (Double Shot) only fly and stick.
        if (swing.ArrowReleased)
        {
            ReleaseArrow(swing.Attacker, swing.Target, null);
            return;
        }
        swing.ArrowReleased = ReleaseArrow(swing.Attacker, swing.Target, swing);
        if (!swing.ArrowReleased)
            swing.ArrowArrived = true;
    }

    static AttackDto BuildSkillHitPacket(int attackerId, Hit[] rows)
    {
        var packet = new AttackDto();
        Hit first = rows[0];
        packet.InitFromNet(attackerId, first.TargetId, first.Damage, first.Flags, 0, 0, 0, 0, 0, 0);
        packet.SetHitList(rows);
        return packet;
    }
}
