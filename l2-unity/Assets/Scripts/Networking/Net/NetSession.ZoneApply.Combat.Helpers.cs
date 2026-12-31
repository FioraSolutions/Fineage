using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using Fineage.Net.Contract;
using UnityEngine;

public sealed partial class NetSession
{
    internal void ApplyChangeWaitType(ChangeWaitTypeNetMsg msg)
    {
        if (msg == null)
            return;
        int objectId = (int)msg.EntityValue;
        if (!TryGateEntityDelta("ChangeWaitType", objectId, msg.EntityGeneration))
            return;

        ChangeWaitTypeDto dto = ChangeWaitTypeDto.FromNet(objectId, msg.WaitType, msg.X, msg.Y, msg.Z);
        WorldApplyIncomingPacketServices.QueueWorld(apply => apply.ChangeWaitType(dto));
    }

    internal void ApplySocialAction(SocialActionNetMsg msg)
    {
        if (msg == null)
            return;
        int objectId = (int)msg.EntityValue;
        if (!TryGateEntityDelta("SocialAction", objectId, msg.EntityGeneration))
            return;

        SocialActionDto dto = SocialActionDto.FromNet(objectId, msg.ActionId);
        WorldApplyIncomingPacketServices.QueueWorld(apply => apply.SocialAction(dto));
    }

    internal void ApplyEntityDie(EntityDieMsg die)
    {
        if (die == null)
            return;
        int objectId = (int)die.EntityValue;
        if (!TryGateEntityDelta("EntityDie", objectId, die.EntityGeneration))
            return;

        DieDto dieDto = DieDto.FromZoneWire(objectId);
        if (CombatTrace.Enabled)
        {
            CombatTrace.NoteDie((int)die.EntityValue);
            CombatTrace.Write("rx.die", "id=" + (int)die.EntityValue);
        }
        if (_combatDie != null) _combatDie.Apply(dieDto);
        else DieApplyIncomingPacketServices.ApplyDie(dieDto);
    }

    internal void ApplyMagicSkillUse(MagicSkillUseNetMsg use)
    {
        var dto = MagicSkillUseDto.FromNet(use);
        if (_skills != null) _skills.ApplyMagicSkillUse(dto);
        else MagicSkillUseApplyIncomingPacketServices.ApplyMagicSkillUse(dto);
    }

    /// <summary>
    /// Mobius onMagicHitTimer: the skill reached hit time. Carries the rolled damage rows of a damage skill, shown by
    /// HitManager at the skill clip's contact. Same world queue as MagicSkillUse, so it never overtakes its cast.
    /// </summary>
    internal void ApplyMagicSkillLaunched(MagicSkillLaunchedNetMsg launched)
    {
        SkillHitNet[] src = launched.Hits ?? System.Array.Empty<SkillHitNet>();
        var hits = new Hit[src.Length];
        for (int i = 0; i < src.Length; i++)
        {
            SkillHitNet row = src[i];
            if (row == null)
                throw new InvalidOperationException(
                    "MagicSkillLaunched null hit row " + i + " casterId=" + launched.CasterObjectId + " skillId=" + launched.SkillId);
            hits[i] = new Hit(row.TargetObjectId, row.Damage, row.Flags);
        }
        var dto = new MagicSkillLaunchedDto();
        dto.InitFromNet(launched.CasterObjectId, launched.SkillId, launched.SkillLevel, launched.TargetObjectIds, hits);
        QueueApplyIncomingPacketServices.QueueWorld(apply => apply.MagicSkillLaunched(dto));
    }

    internal void ApplyMagicSkillCanceled(MagicSkillCanceledNetMsg canceled)
    {
        MagicSkillCanceledDto dto = MagicSkillCanceledDto.FromNet(canceled.ObjectId);
        QueueApplyIncomingPacketServices.QueueWorld(apply => apply.MagicSkillCanceled(dto));
    }

    internal void ApplyRevive(ReviveNetMsg revive)
    {
        var dto = new ReviveDto { ObjectId = revive.ObjectId };
        if (_presence != null) _presence.ApplyRevive(dto);
        else ReviveApplyIncomingPacketServices.ApplyRevive(dto);
    }

    internal void ApplyTeleportToLocation(TeleportToLocationNetMsg teleport)
    {
        TeleportToLocationDto dto = TeleportToLocationDto.FromZoneWire(
            teleport.ObjectId, teleport.X, teleport.Y, teleport.Z, teleport.Heading);
        if (_presence != null) _presence.ApplyTeleportToLocation(dto);
        else TeleportToLocationApplyIncomingPacketServices.ApplyTeleportToLocation(dto);
    }

    internal void ApplyAbnormalStatusUpdate(AbnormalStatusUpdateNetMsg update)
    {
        // FanoutAbnormal goes to owner + knownlist. Self → BufferPanel. Peers → entity TargetEffects
        // for TargetWindow (Mobius PartySpelled), never wipe the local buff tray.
        AbnormalEffectNet[] src = update.Effects ?? System.Array.Empty<AbnormalEffectNet>();
        var effects = new NetAbnormalEffect[src.Length];
        for (int i = 0; i < src.Length; i++)
        {
            AbnormalEffectNet e = src[i] ?? new AbnormalEffectNet();
            effects[i] = new NetAbnormalEffect
            {
                Id = e.Id,
                Value = e.Value,
                DurationSeconds = e.DurationSeconds,
                Slot = e.Slot ?? "",
                Visual = e.Visual ?? ""
            };
        }

        AbnormalStatusUpdateDto dto = AbnormalStatusUpdateDto.FromZoneEffects(update.ObjectId, effects);
        PlayerEntity local = DomainPacketServices.LocalPlayer;
        // EnterWorld can deliver AbnormalStatusUpdate before LocalPlayer is bound — use SessionObjectId.
        bool self = update.ObjectId == 0
            || (SessionObjectId != 0 && update.ObjectId == SessionObjectId)
            || (local != null && local.Identity != null && update.ObjectId == local.Identity.Id);
        if (self)
        {
            if (_status == null)
                throw new System.InvalidOperationException("NetSession StatusApplyService is not bound.");
            _status.ApplyAbnormalStatusUpdate(dto);
            return;
        }

        // A summon's abnormal row is the PetStatusWnd tray (PetStatusWnd.uc HandlePetStatusSpelledList), not the
        // target window: the owner sees the pet's buffs/debuffs in its own window.
        PetStatusPacketServices.Window?.ApplyAbnormals(update.ObjectId, dto.ListEffect);

        if (_status == null)
            throw new System.InvalidOperationException("NetSession StatusApplyService is not bound.");
        _status.ApplyPeerAbnormalStatusUpdate(dto);
    }
}
