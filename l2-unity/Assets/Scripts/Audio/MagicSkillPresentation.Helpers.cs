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

        AnimChannel.Begin(AnimChannel.Kind.Cast);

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

    public static void EndCastChannel()
    {
        float barRem = CastBarOverlay.Remaining01;
        Debug.Log(
            "[CastSync] CAST.end channel t=" + Time.realtimeSinceStartup.ToString("F3") +
            " barRemainPct=" + (barRem < 0f ? -1f : barRem * 100f).ToString("F0"));
        AnimChannel.End(AnimChannel.Kind.Cast);
        CastMoveLock.Clear();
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
        EndCastChannel();
        if (PlayerStatePacketServices.PlayerState != null)
            PlayerStatePacketServices.PlayerState.NotifyEvent(Event.CANCEL);
    }
}
