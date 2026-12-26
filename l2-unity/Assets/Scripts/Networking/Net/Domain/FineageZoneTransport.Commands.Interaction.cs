using Fineage.Net.Contract;
using UnityEngine;
using System;

public sealed partial class FineageZoneTransport
{
    bool TrySendInteractionCommands(INetworkCommand command)
    {
        RequestSay2Command netSay = command as RequestSay2Command;
        if (netSay != null)
        {
            int chatType = netSay.Data != null ? netSay.Data.Type : NetChat.All;
            Session.SendSay(netSay.Message, chatType, netSay.TargetName);
            return true;
        }

        RequestMagicSkillUseCommand netSkill = command as RequestMagicSkillUseCommand;
        if (netSkill != null)
        {
            // Mobius Player.useMagic: the client never stops itself on the press. Conditions
            // (MP / reuse / weapon / unsuitable terms / fake death) are refused with SystemMessage +
            // ActionFailed and the run simply continues on both sides; the zone halts the hero and
            // fans MagicSkillUse only when the cast really starts (thinkCast -> clientStopMoving),
            // which is what the cast-halt presentation listens to. A press-side halt here (with a
            // resume-on-reject guess) kept a second, client-side truth about movement and left the
            // hero running in place on every refusal the guess did not cover — removed. A refusal
            // carries no movement packet at all (Mobius ActionFailed only), so nothing client-side
            // needs to compensate. The local reuse/MP copy only greys the skillbar.
            int targetId = ResolveSelectedTargetObjectId();
            bool ctrl = netSkill.CtrlPressed != 0;
            SkillActivationGate.OnRequested(netSkill.SkillId);
            Session.SendUseSkill(netSkill.SkillId, targetId, ctrl);
            return true;
        }

        if (command is RequestRestartCommand)
        {
            Session.SendRestartRequest();
            return true;
        }

        RequestRestartPointCommand netRevive = command as RequestRestartPointCommand;
        if (netRevive != null)
        {
            Session.SendReviveRequest(netRevive.Action);
            return true;
        }

        // Mobius trainer window: RequestAcquireSkillInfo / RequestAcquireSkill go straight to the zone.
        RequestAcquireSkillInfoCommand netSkillInfo = command as RequestAcquireSkillInfoCommand;
        if (netSkillInfo != null)
        {
            Session.SendRequestAcquireSkillInfo(
                netSkillInfo.SkillId, netSkillInfo.SkillLevel, netSkillInfo.SkillType);
            return true;
        }

        RequestAcquireSkillCommand netSkillLearn = command as RequestAcquireSkillCommand;
        if (netSkillLearn != null)
        {
            Session.SendRequestAcquireSkill(
                netSkillLearn.SkillId, netSkillLearn.SkillLevel, netSkillLearn.SkillType);
            return true;
        }

        RequestBypassToServerCommand netBypass = command as RequestBypassToServerCommand;
        if (netBypass != null)
        {
            string bypass = netBypass.Bypass ?? "";
            // //give → admin_give; zone also accepts admin_create_item.
            if (IsAdminBypass(bypass) && NetGiveCommand.TryParse(bypass, out int giveItemId, out int giveCount))
                bypass = "admin_create_item " + giveItemId + " " + giveCount;

            NetBypassTarget.Resolution target = NetBypassTarget.Resolve(
                bypass, NetNpcSession.ActiveNpcObjectId, NetNpcSession.WindowsOpen);
            if (target.Kind == NetBypassTarget.Kind.Refuse)
            {
                Debug.LogError(NetBypassTarget.RefuseLogMessage(
                    bypass, NetNpcSession.ActiveNpcObjectId, NetNpcSession.WindowsOpen));
                return true;
            }

            if (target.Kind == NetBypassTarget.Kind.SendWithoutNpc)
            {
                Debug.LogWarning(
                    "[npc-link] bypass '" + bypass + "' sent without an NPC: the open page has no NPC object id " +
                    "(ActiveNpcObjectId=" + NetNpcSession.ActiveNpcObjectId + ", WindowsOpen=" +
                    NetNpcSession.WindowsOpen + "); the zone validates it against the page it last showed.");
            }

            Session.SendNpcLink(target.NpcObjectId, bypass);
            return true;
        }

        return false;
    }
}

