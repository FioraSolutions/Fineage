using UnityEngine;
using System;

public static partial class MagicSkillPresentation
{
    public static void PresentLocal(Entity entity, MagicSkillUseDto dto)
    {
        if (entity == null || dto == null)
            return;

        switch (Classify(dto))
        {
            case MagicSkillUseKind.Charge:
                EntityActionSkill.TryApplyWeaponCharge(entity, dto);
                return;
            case MagicSkillUseKind.Potion:
                SetupDurationHelper.PlayPotionEffect(entity, dto);
                return;
            case MagicSkillUseKind.Presentation:
                InterludePacketPresentationApply.TryApplyMagicSkillUse(entity, dto);
                return;
        }

        // Interlude toggle (skillgrp operate_type 3): the client applies it and only redraws the toggle marker.
        // Toggles carry no animation, no cast bar, no cast/shot art and no hero voice — the skillsoundgrp table has
        // no row for them, so every "war_cry"/"battle_roar" line we played here was invented.
        if (SkillToggleRules.IsToggle(dto.SkillId, dto.SkillLvl, dto.SkillGrp))
            return;

        if (PlayerStatePacketServices.PlayerState == null)
        {
            Debug.LogWarning(
                "[MagicSkills] PresentLocal no PlayerStateMachine skill=" + dto.SkillId +
                " lv=" + dto.SkillLvl + " hit=" + dto.HitTime);
            return;
        }

        // Checked before the hold is opened: a duplicate presentation throws here and opens nothing, so no unbound hold is
        // left current (the check is the same one BindCastHold applies).
        dto.RequireCastHoldUnbound();
        dto.BindCastHold(AnimChannel.Begin(AnimChannel.Kind.Cast, dto.AttackerObjId));

        CastMoveLock.Begin(dto.HitTime);
        LocalCastStop.HaltForCast();

        SkillCastSound.OnMagicSkillUse(entity, dto);

        if (entity == DomainPacketServices.LocalPlayer)
        {
            try { CastBarOverlay.Begin(dto.HitTime, dto.SkillId); }
            catch (System.Exception bar) { Debug.LogWarning("[CastBar] " + bar.Message); }
        }

        Skillgrp grp = dto.SkillGrp;
        if (grp == null && TablePacketServices.SkillGrps != null)
            grp = TablePacketServices.SkillGrps.GetSkill(dto.SkillId, dto.SkillLvl);

        bool isMagic = grp == null || grp.IsMagic == 1 || SetupDurationHelper.IsCastStyleCombo(dto);
        Debug.Log(
            "[CastSync] CAST.begin skill=" + dto.SkillId +
            " lv=" + dto.SkillLvl +
            " hitMs=" + dto.HitTime +
            " target=" + dto.TargetId +
            " grp=" + (grp != null) +
            " anim=[" + (grp != null ? grp.Animation : "-") + "]" +
            " intention=" + (isMagic ? "MAGIC" : "PHYS") +
            " t0=" + Time.realtimeSinceStartup.ToString("F3"));
        PlayerStatePacketServices.PlayerState.ChangeIntention(
            isMagic ? Intention.INTENTION_MAGIC_ATTACK : Intention.INTENTION_PHYSICAL_SKILLS_ATTACK,
            dto);
        if (!isMagic)
            BeginLocalSkillSwing(entity, dto);
    }

    /// <summary>
    /// The hero's physical skill clip is the swing: HitManager shows the server's MagicSkillLaunched rows at its
    /// AnimNotify_AttackShot (melee) or when its arrow arrives (bow), like the auto-attack.
    /// </summary>
    static void BeginLocalSkillSwing(Entity entity, MagicSkillUseDto dto)
    {
        HitManager hits = CombatPacketServices.Hits;
        if (hits == null || entity.Identity == null || dto.TargetId == entity.Identity.Id)
            return;
        Entity target = GamePacketServices.GameWorld != null
            ? GamePacketServices.GameWorld.GetEntityNoLockSync(dto.TargetId)
            : null;
        if (target == null || target.IsDead())
            return;
        hits.BeginSkillSwing(entity, target, dto.SkillId);
    }

    /// <summary>
    /// Releases the hold this run took, and the move lock and cast bar with it. The cast slot is
    /// global: only the holder whose stamp is still current releases; a stale handle means a newer
    /// cast owns the channel, so it is a no-op.
    /// </summary>
    /// <returns>true when this call released the slot.</returns>
    public static bool ReleaseCastChannel(in AnimChannel.Handle handle)
    {
        bool released = AnimChannel.End(handle);
        if (!released)
            return false;

        LogEnd(true);
        CastMoveLock.Clear();
        return true;
    }

    /// <summary>
    /// Authoritative cancel of <paramref name="objectId"/>'s cast, not a run exit: the zone said
    /// <c>MagicSkillCanceled</c>, Escape asked to drop the cast, a pose/stun/death interrupted it, or
    /// the owner despawned. The cancel is addressed by the run's <b>owner objectId</b>, never "the
    /// local player": a watcher receives <c>MagicSkillCanceled</c> for any caster in view, and cutting
    /// the local cast because someone else's cast ended would break a live skill. It takes no entity
    /// lookup — the channel records its owner, so a cancel for another entity is simply not ours.
    ///
    /// The owner's awaited phase ends as <see cref="PhaseAwaitResult.Cancelled"/>; its run then exits
    /// once through its single exit, and the hold release there is a no-op on the already-dropped
    /// slot. Never use this from a run that may have been replaced — that is a hold release.
    /// </summary>
    /// <returns>true when this call dropped the channel (this entity owned it).</returns>
    public static bool CancelCastChannel(int objectId, string reason)
    {
        // Ownership is read BEFORE the awaited phase is ended: ending it resumes the run, which exits
        // and releases its own hold, so afterwards the slot no longer says who owned it and the cast
        // bar / move lock of this cast would never be cancelled.
        bool ownsChannel = AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, objectId);
        if (ownsChannel)
        {
            Debug.Log(
                "[CastSync] CAST.cancel channel objectId=" + objectId +
                " reason=" + reason +
                " t=" + Time.realtimeSinceStartup.ToString("F3"));
            AnimChannel.Clear();
            CastMoveLock.Clear();
            CastBarOverlay.Cancel();
        }

        // The run awaiting this pawn's phase leaves its chain either way; leaving it awaiting would
        // hang it forever. The await returns Cancelled, the run exits once as a cancelled cast; its
        // own release is a no-op on the slot already dropped above.
        // The cancel is addressed to this pawn's current generation only (CancelAnimationTrack): a
        // late cancel for a despawned pawn cannot end the phase of a respawned one with the same id.
        IAnimationManager animations = AnimationPacketServices.Animations;
        if (animations != null && animations.TryGetEntityHandle(objectId, out EntityHandle entity))
            animations.CancelAnimationTrack(entity, reason);
        return ownsChannel;
    }

    static void LogEnd(bool released)
    {
        float barRem = CastBarOverlay.Remaining01;
        Debug.Log(
            "[CastSync] CAST.end channel t=" + Time.realtimeSinceStartup.ToString("F3") +
            " barRemainPct=" + (barRem < 0f ? -1f : barRem * 100f).ToString("F0") +
            " released=" + released);
    }

    /// <summary>
    /// Abort the cast the local player is presenting, exactly as the zone's <c>MagicSkillCanceled</c> does
    /// (<c>player.abortCast()</c>): cast bar, pending skill swing rows, cast clip and the state machine's CANCEL all
    /// end together. Input (Escape → <c>RequestTargetCanceld</c>) and the server's answer go through the same point so
    /// the two can never disagree about whether a cast is in flight.
    /// </summary>
    public static void AbortLocalCast()
    {
        CastBarOverlay.Cancel();
        CombatPacketServices.Hits?.CancelSkillSwing(DomainPacketServices.LocalPlayer);
        CombatPacketServices.Facing?.EndFollowLocal("cast-aborted");
        Entity local = DomainPacketServices.LocalPlayer;
        if (local?.Identity != null)
            CancelCastChannel(local.Identity.Id, "abort-local");
        if (PlayerStatePacketServices.PlayerState != null)
            PlayerStatePacketServices.PlayerState.NotifyEvent(Event.CANCEL);
    }
}
