using System;
using UnityEngine;
using System.Collections.Generic;

public sealed partial class WorldPacketApply
{
    public void SocialAction(SocialActionDto dto)
    {
        if (dto == null)
            return;
        Entity entity = GetEntity(dto.ObjectId);
        if (entity == null)
            entity = LocalCasterOrNull(dto.ObjectId);
        EntityWorldApply apply;
        if (entity == null)
        {
            Debug.LogError(
                "[SocialAction] dropped: no entity objectId=" + dto.ObjectId + " actionId=" + dto.ActionId);
            return;
        }

        if (!TryResolve(entity, out apply))
        {
            Debug.LogError(
                "[SocialAction] dropped: no world apply for entity objectId=" + dto.ObjectId +
                " actionId=" + dto.ActionId + " type=" + entity.GetType().Name);
            return;
        }

        // Mobius SocialAction — gesture ids 2–14, 15 = level-up (SocialAction.LEVEL_UP).
        apply.OnSocialAction(entity, dto);
    }

    public void ChangeWaitType(ChangeWaitTypeDto dto)
    {
        if (dto == null)
            return;
        Entity entity = GetEntity(dto.ObjectId);
        if (entity == null)
            entity = LocalCasterOrNull(dto.ObjectId);
        EntityWorldApply apply;
        if (entity == null)
        {
            Debug.LogError(
                "[ChangeWaitType] dropped: no entity objectId=" + dto.ObjectId +
                " waitType=" + (int)dto.WaitType);
            return;
        }

        if (!TryResolve(entity, out apply))
        {
            Debug.LogError(
                "[ChangeWaitType] dropped: no world apply for objectId=" + dto.ObjectId +
                " waitType=" + (int)dto.WaitType + " type=" + entity.GetType().Name);
            return;
        }

        apply.OnChangeWaitType(entity, dto);
    }

    public void MagicSkillCanceled(MagicSkillCanceledDto dto)
    {
        if (dto == null)
            return;
        if (SkillCastEndLedger.ConsumeStaleServerCancel(dto.ObjectId))
        {
            // Stale ack of a cast the local player already aborted with Escape, arriving after a newer cast started.
            Debug.Log("[CastSync] CAST.cancel SKIP stale MagicSkillCanceled caster=" + dto.ObjectId +
                      " t=" + Time.realtimeSinceStartup.ToString("F3"));
            return;
        }
        // The cast is over for everybody: whoever was facing a target for it stops (one end point for local and remote).
        CombatPacketServices.Facing?.EndFollow(dto.ObjectId, "skill-canceled");
        SkillCastPipelinePacketServices.Pipeline.CancelCast(dto.ObjectId, "magic-skill-canceled-packet");
        Entity entity = GetEntity(dto.ObjectId);
        EntityWorldApply apply;
        if (entity == null || !TryResolve(entity, out apply))
            return;
        if (entity == DomainPacketServices.LocalPlayer)
        {
            // Same abort the input path (Escape → RequestTargetCanceld) runs, so the cast bar, the pending swing rows,
            // the cast clip and the state machine can never disagree about whether a cast is in flight.
            MagicSkillPresentation.AbortLocalCast(serverAck: true);
            return;
        }

        apply.OnMagicSkillCanceled(entity, dto);
    }

    public void MagicSkillUse(MagicSkillUseDto dto)
    {
        if (dto == null)
            return;



        Entity entity = GetEntity(dto.AttackerObjId);
        if (entity == null)
            entity = LocalCasterOrNull(dto.AttackerObjId);
        if (entity == null)
        {
            Debug.LogError(
                "[MagicSkillUse] dropped: no entity objectId=" + dto.AttackerObjId +
                " skillId=" + dto.SkillId + " level=" + dto.SkillLvl);
            return;
        }

        EntityWorldApply apply;
        if (!TryResolve(entity, out apply))
        {
            Debug.LogError(
                "[MagicSkillUse] dropped: no world apply objectId=" + dto.AttackerObjId +
                " skillId=" + dto.SkillId + " type=" + entity.GetType().Name);
            return;
        }



        MagicSkillUseTrace.Begin(dto.SkillId);
        try
        {
            // Every caster — the hero, another player, an NPC — opens its own cast lease and animation hold here, before its
            // skill run is started by the apply below (#2226 5b S5: same hold + lease cycle, no local-player special case).
            if (MagicSkillPresentation.OpensCast(dto))
                SkillCastPipelinePacketServices.Pipeline.PrepareIncomingCast(dto);
            // Local player: presentation is inside PlayerWorldApply → MagicSkillPresentation.
            // CharInfo / NPC: apply only (EntityActionSkill owns remote anim + SkillCastSound there).
            apply.OnMagicSkillUse(entity, dto);
            if (entity != DomainPacketServices.LocalPlayer)
            {
                try { SkillCastSound.OnMagicSkillUse(entity, dto); }
                catch (Exception sfx) { Debug.LogWarning("[SkillCastSound] " + sfx.Message); }
            }
        }
        finally
        {
            MagicSkillUseTrace.End();
        }
    }

    public void MagicSkillLaunched(MagicSkillLaunchedDto dto)
    {
        if (dto == null)
            return;

        Entity entity = GetEntity(dto.ObjectId);
        if (entity == null)
            entity = LocalCasterOrNull(dto.ObjectId);
        if (entity == null)
            return;

        // skillsoundgrp spelleffect_sound_3 (*_explotion) on impact.
        try { SkillCastSound.OnMagicSkillLaunched(entity, dto); }
        catch (Exception sfx) { Debug.LogWarning("[SkillCastSound] launched " + sfx.Message); }
        if (dto.Hits.Length > 0)
        {
            HitManager hits = CombatPacketServices.Hits;
            if (hits == null)
            {
                Debug.LogError("[Skill] MagicSkillLaunched rows dropped: no HitManager casterId=" + dto.ObjectId +
                               " skillId=" + dto.SkillId);
                return;
            }
            SkillCastPipelinePacketServices.Pipeline.OnSkillHitRows(entity, dto.SkillId, dto.SkillLvl, dto.Hits);
        }
    }
}
