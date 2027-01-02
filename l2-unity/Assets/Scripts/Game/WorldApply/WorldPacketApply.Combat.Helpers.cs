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

        Entity entity = GetEntity(dto.ObjectId);
        if (entity == null)
            entity = LocalCasterOrNull(dto.ObjectId);
        if (entity == null)
        {
            if (TryDeferCastCanceled(dto.ObjectId))
                return;
            return;
        }

        // The cast is over for everybody: whoever was facing a target for it stops (one end point for local and remote).
        CombatPacketServices.Facing?.EndFollow(dto.ObjectId, "skill-canceled");
        SkillCastPipelinePacketServices.Pipeline.CancelCast(dto.ObjectId, "magic-skill-canceled-packet");
        EntityWorldApply apply;
        if (!TryResolve(entity, out apply))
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
            if (TryDeferCastUse(dto))
                return;
            if (TryBufferOrphanCastUse(dto))
                return;
            WarnUnknownMagicSkillCaster(dto.AttackerObjId, dto.SkillId);
            return;
        }

        ApplyMagicSkillUseNow(entity, dto);
    }

    /// <summary>Remote cast audio: a normal cast that is not on a dead pawn (charges/potions/toggles skip OnMagicSkillUse).</summary>
    static bool ShouldScheduleRemoteCastAudio(Entity entity, MagicSkillUseDto dto) =>
        entity != null && !entity.IsDead() && dto != null && MagicSkillPresentation.OpensCast(dto);

    /// <summary>Apply aborted without binding a pipeline generation — drop the release timers opened for this packet.</summary>
    static void RollbackRemoteCastAudioIfPipelineUnbound(int casterId, int skillId)
    {
        if (casterId <= 0)
            return;
        SkillCastEndLedger.CastEndRecord record = SkillCastEndLedger.CurrentOf(casterId);
        if (record == null || record.Ended || record.PipelineGeneration != 0)
            return;
        if (record.SkillId != 0 && skillId != 0 && record.SkillId != skillId)
            return;
        SkillCastSound.EndCast(casterId, "apply-aborted");
    }

    public void MagicSkillLaunched(MagicSkillLaunchedDto dto)
    {
        if (dto == null)
            return;

        Entity entity = GetEntity(dto.ObjectId);
        if (entity == null)
            entity = LocalCasterOrNull(dto.ObjectId);
        if (entity == null)
        {
            TryDeferCastLaunched(dto);
            return;
        }

        ApplyMagicSkillLaunchedNow(entity, dto);
    }
}
