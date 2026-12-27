using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using Fineage.Net.Contract;
using UnityEngine;
using System.Collections.Generic;

public sealed partial class NetSession
{
    internal void ApplyTargetSelected(TargetSelectedNetMsg msg) =>
        TargetSelectionRoute.Selected(msg, _targetSelectionSink ??= new TargetSelectionSink(this));

    internal void ApplyTargetUnselected(TargetUnselectedNetMsg msg) =>
        TargetSelectionRoute.Unselected(msg, _targetSelectionSink ??= new TargetSelectionSink(this));

    TargetSelectionSink _targetSelectionSink;

    /// <summary>Own selection → target window; a peer's selection → that pawn's aim in the world (#2191).</summary>
    sealed class TargetSelectionSink : ITargetSelectionSink
    {
        readonly NetSession _session;
        public TargetSelectionSink(NetSession session) { _session = session; }

        public void OwnSelected(MyTargetSelectDto dto)
        {
            if (_session._combatTarget != null) _session._combatTarget.ApplyMyTargetSelected(dto);
            else MyTargetSelectedApplyIncomingPacketServices.ApplyMyTargetSelected(dto);
        }

        public void OwnCleared(int clearedTargetObjectId)
        {
            TargetManager targetsAtReceive = TargetPacketServices.Targets;
            int serialAtReceive = targetsAtReceive != null ? targetsAtReceive.TargetSelectionSerial : 0;
            if (_session._combatTarget != null)
                _session._combatTarget.ClearTargetFromZone(clearedTargetObjectId, serialAtReceive);
            else
            {
                QueueApplyIncomingPacketServices.Queue(() =>
                {
                    TargetManager targets = TargetPacketServices.Targets;
                    targets?.TryClearTargetSilentlyIfMatches(clearedTargetObjectId, serialAtReceive);
                });
            }
        }

        public void PeerSelected(int selectorObjectId, int targetObjectId) =>
            QueueApplyIncomingPacketServices.QueueWorld(apply => apply.PeerTargetSelected(selectorObjectId, targetObjectId));

        public void PeerCleared(int selectorObjectId) =>
            QueueApplyIncomingPacketServices.QueueWorld(apply => apply.PeerTargetSelected(selectorObjectId, 0));
    }

    internal void ApplyAttackState(AttackStateMsg attack)
    {
        AttackHitNet[] extraSrc = attack.ExtraHits;
        int extraCount = extraSrc != null ? extraSrc.Length : 0;
        int[] extraDamage = null;
        int[] extraFlags = null;
        if (extraCount > 0)
        {
            extraDamage = new int[extraCount];
            extraFlags = new int[extraCount];
            for (int i = 0; i < extraCount; i++)
            {
                AttackHitNet row = extraSrc[i];
                extraDamage[i] = row != null ? row.Damage : 0;
                extraFlags[i] = row != null ? row.Flags : 0;
            }
        }

        int targetId = (int)attack.TargetValue;
        if (CombatTrace.Enabled)
            CombatTrace.Write("rx.attack",
                "atk=" + (int)attack.AttackerValue + " tgt=" + targetId + " dmg=" + attack.Damage +
                " flags=" + attack.Flags + " extraHits=" + extraCount +
                (extraCount > 0 ? " dmg2=" + extraDamage[0] + " flags2=" + extraFlags[0] : ""));
        var dto = new AttackDto();
        dto.InitFromNet(
            (int)attack.AttackerValue,
            targetId,
            attack.Damage,
            attack.Flags,
            attack.AttackerX,
            attack.AttackerY,
            attack.AttackerZ,
            attack.TargetX,
            attack.TargetY,
            attack.TargetZ);
        if (extraCount > 0)
        {
            dto.SetHitList(AttackHitPresentation.BuildHitList(
                targetId,
                attack.Damage,
                attack.Flags,
                extraDamage,
                extraFlags));
        }
        if (_combatAttack != null) _combatAttack.Apply(dto);
        else AttackApplyIncomingPacketServices.ApplyAttack(dto);
    }

    internal void ApplyAutoAttackStart(int entityId)
    {
        AutoAttackStartDto dto = AutoAttackStartDto.FromNet(entityId);
        WorldApplyIncomingPacketServices.QueueWorld(apply => apply.AutoAttackStart(dto));
    }

    internal void ApplyAutoAttackStop(int entityId)
    {
        AutoAttackStopDto dto = AutoAttackStopDto.FromNet(entityId);
        WorldApplyIncomingPacketServices.QueueWorld(apply => apply.AutoAttackStop(dto));
    }

    internal void ApplyStatusUpdate(StatusUpdateNetMsg status)
    {
        var attributes = new System.Collections.Generic.List<StatusUpdate.Attribute>();
        int n = status.AttributeIds == null || status.Values == null
            ? 0
            : Mathf.Min(status.AttributeIds.Length, status.Values.Length);
        for (int i = 0; i < n; i++)
            attributes.Add(new StatusUpdate.Attribute(status.AttributeIds[i], status.Values[i]));
        if (CombatTrace.Enabled)
        {
            // Interlude StatusUpdate CUR_HP = 0x09: only the HP-carrying updates matter for the hit timeline.
            for (int i = 0; i < n; i++)
            {
                if (status.AttributeIds[i] != 0x09)
                    continue;
                CombatTrace.Write("rx.status", "id=" + (int)status.EntityValue + " hp=" + status.Values[i] + " attrs=" + n);
                break;
            }
        }
        if (_statusUpdate != null) _statusUpdate.Apply((int)status.EntityValue, attributes, status.HpIsSkillCost);
        else StatusUpdateApplyIncomingPacketServices.ApplyStatusUpdate((int)status.EntityValue, attributes, status.HpIsSkillCost);
    }
}
