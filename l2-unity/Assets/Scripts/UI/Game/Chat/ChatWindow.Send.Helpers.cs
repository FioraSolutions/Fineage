using System;
using UnityEngine.UIElements;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

public partial class ChatWindow
{
    void ExecutePlayerCommand(PlayerCommandData command, string argument)
    {
        ChatPlayerCommandRoute route = ChatPlayerCommandRoutes.Resolve(command, argument);
        switch (route.Kind)
        {
            case ChatPlayerCommandRouteKind.ActionUse:
                RunActionUseFromChat(command, route.ActionId);
                return;

            case ChatPlayerCommandRouteKind.TargetByName:
                ExecuteTargetByName(route.Argument);
                return;

            case ChatPlayerCommandRouteKind.TargetNext:
                ExecuteTargetNext();
                return;

            case ChatPlayerCommandRouteKind.Attack:
                ExecuteAttack(force: false);
                return;

            case ChatPlayerCommandRouteKind.AttackForce:
                ExecuteAttack(force: true);
                return;

            case ChatPlayerCommandRouteKind.Pickup:
                ExecutePickupNearestItem();
                return;

            case ChatPlayerCommandRouteKind.Assist:
                ExecuteAssist(route.Argument);
                return;

            case ChatPlayerCommandRouteKind.PartyInvite:
            {
                int targetId = ResolveTargetObjectIdForCommand(route.Argument, command.Command);
                if (targetId > 0)
                    ZoneCommands.Send(new RequestJoinPartyCommand(targetId, AppliedGameOptions.PartyLooting()));
                return;
            }

            case ChatPlayerCommandRouteKind.PartyLeave:
                ZoneCommands.Send(new RequestWithdrawalPartyCommand());
                return;

            case ChatPlayerCommandRouteKind.PartyDismiss:
            {
                int targetId = ResolveTargetObjectIdForCommand(route.Argument, command.Command);
                if (targetId > 0)
                    ZoneCommands.Send(new RequestOustPartyMemberCommand(targetId));
                return;
            }

            case ChatPlayerCommandRouteKind.Trade:
            {
                int targetId = ResolveTargetObjectIdForCommand(route.Argument, command.Command);
                if (targetId > 0)
                    ZoneCommands.Send(new RequestTradeCommand(targetId));
                return;
            }

            case ChatPlayerCommandRouteKind.FriendInvite:
            {
                string name = ResolveTargetNameForCommand(route.Argument);
                if (!string.IsNullOrEmpty(name))
                    ZoneCommands.Send(new RequestFriendInviteCommand(name));
                return;
            }

            case ChatPlayerCommandRouteKind.FriendList:
                ZoneCommands.Send(new RequestFriendListCommand());
                return;

            case ChatPlayerCommandRouteKind.FriendDelete:
            {
                string name = ResolveTargetNameForCommand(route.Argument);
                if (!string.IsNullOrEmpty(name))
                    ZoneCommands.Send(new RequestFriendDeleteCommand(name));
                return;
            }

            case ChatPlayerCommandRouteKind.Block:
            case ChatPlayerCommandRouteKind.Unblock:
            {
                string name = ResolveTargetNameForCommand(route.Argument);
                if (!string.IsNullOrEmpty(name))
                    ZoneCommands.Send(new RequestBlockCommand(route.BlockType, name));
                return;
            }

            case ChatPlayerCommandRouteKind.BlockList:
            case ChatPlayerCommandRouteKind.AllBlock:
            case ChatPlayerCommandRouteKind.AllUnblock:
                ZoneCommands.Send(new RequestBlockCommand(route.BlockType, string.Empty));
                return;

            case ChatPlayerCommandRouteKind.DwarvenManufacture:
                new DwarvenManufactureAction().UseAction();
                return;

            case ChatPlayerCommandRouteKind.GeneralManufacture:
                new GeneralManufactureAction().UseAction();
                return;

            case ChatPlayerCommandRouteKind.Evaluate:
                new RecommendAction().UseAction();
                return;

            case ChatPlayerCommandRouteKind.UserCommand:
                ZoneCommands.Send(new RequestUserCommandCommand(route.CommandId));
                return;
        }
    }

    static void RunActionUseFromChat(PlayerCommandData command, int actionId)
    {
        PlayerActions actions = ShortcutPacketServices.Actions;
        if (actions == null)
        {
            throw new InvalidOperationException(
                "[Chat] " + command.Command + " → RequestActionUse actionId=" + actionId +
                " not sent: PlayerActions not bound.");
        }

        actions.UseAction((ActionType)actionId);
    }

    static void ExecuteTargetByName(string name)
    {
        if (string.IsNullOrEmpty(name))
            return;

        Entity found = FindNearestEntityByName(name, includeLocalPlayer: true);
        if (found == null || found.Identity == null)
            return;

        TargetManager targets = ControllerPacketServices.Targets;
        if (targets != null)
            targets.SetTarget(new ObjectData(found.gameObject), "#ffffff");

        var l2jpos = found.Identity.GetL2jPos();
        ZoneCommands.Send(new ClickActionCommand(
            found.Identity.Id, (int)l2jpos.x, (int)l2jpos.y, (int)l2jpos.z, 0, forceAttackWire: false));
    }

    static void ExecuteTargetNext()
    {
        TargetManager targets = ControllerPacketServices.Targets;
        if (targets != null)
            targets.NextTarget();
    }

    static void ExecuteAttack(bool force)
    {
        TargetManager targets = ControllerPacketServices.Targets;
        if (force && targets != null && targets.HasTarget())
            targets.SetAttackTarget();

        PlayerActions actions = ShortcutPacketServices.Actions;
        if (actions != null)
            actions.UseAttackAction(force);
    }

    static void ExecutePickupNearestItem()
    {
        World world = WorldApplyIncomingPacketServices.GameWorld;
        PlayerEntity self = DomainPacketServices.LocalPlayer;
        if (world == null || self == null || self.transform == null)
            return;

        Vector3 origin = self.transform.position;
        Entity nearestItem = null;
        float bestDistSq = float.MaxValue;

        world.ForEachEntity(entity =>
        {
            if (!(entity is ItemEntity) || entity.Identity == null || entity.transform == null)
                return;

            float dSq = (entity.transform.position - origin).sqrMagnitude;
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                nearestItem = entity;
            }
        });

        if (nearestItem == null || nearestItem.Identity == null)
            return;

        var l2jpos = nearestItem.Identity.GetL2jPos();
        ZoneCommands.Send(new ClickActionCommand(
            nearestItem.Identity.Id, (int)l2jpos.x, (int)l2jpos.y, (int)l2jpos.z, 0, forceAttackWire: false));
    }

    static void ExecuteAssist(string name)
    {
        Entity source = !string.IsNullOrEmpty(name)
            ? FindNearestEntityByName(name, includeLocalPlayer: false)
            : GetSelectedTargetEntity();

        if (source == null || source.TargetId <= 0)
            return;

        TargetManager targets = ControllerPacketServices.Targets;
        if (targets != null)
            targets.NextTargetById(source.TargetId, "#ffffff");

        World world = WorldApplyIncomingPacketServices.GameWorld;
        Entity targetEntity = world != null ? world.GetEntityNoLockSync(source.TargetId) : null;
        if (targetEntity != null && targetEntity.Identity != null)
        {
            var l2jpos = targetEntity.Identity.GetL2jPos();
            ZoneCommands.Send(new ClickActionCommand(
                targetEntity.Identity.Id, (int)l2jpos.x, (int)l2jpos.y, (int)l2jpos.z, 0, forceAttackWire: false));
        }
    }

    static int ResolveTargetObjectIdForCommand(string argument, string commandName)
    {
        if (!string.IsNullOrEmpty(argument))
        {
            Entity named = FindNearestEntityByName(argument, includeLocalPlayer: false);
            if (named != null && named.Identity != null)
                return named.Identity.Id;

            Debug.LogWarning("[Chat] " + commandName + " target '" + argument + "' not found among visible entities.");
            return 0;
        }

        TargetManager targets = ControllerPacketServices.Targets;
        TargetData selected = targets != null ? (targets.Target ?? targets.AttackTarget) : null;
        return selected != null && selected.Identity != null ? selected.Identity.Id : 0;
    }

    static string ResolveTargetNameForCommand(string argument)
    {
        if (!string.IsNullOrEmpty(argument))
            return argument;

        TargetManager targets = ControllerPacketServices.Targets;
        TargetData selected = targets != null ? (targets.Target ?? targets.AttackTarget) : null;
        return selected != null && selected.Identity != null && !string.IsNullOrEmpty(selected.Identity.Name)
            ? selected.Identity.Name
            : string.Empty;
    }

    static Entity GetSelectedTargetEntity()
    {
        TargetManager targets = ControllerPacketServices.Targets;
        TargetData selected = targets != null ? (targets.Target ?? targets.AttackTarget) : null;
        return selected != null ? selected.GetEntity() : null;
    }

    static Entity FindNearestEntityByName(string name, bool includeLocalPlayer)
    {
        if (string.IsNullOrEmpty(name))
            return null;

        PlayerEntity self = DomainPacketServices.LocalPlayer;
        if (includeLocalPlayer && self != null && self.Identity != null &&
            string.Equals(self.Identity.Name, name, StringComparison.OrdinalIgnoreCase))
        {
            return self;
        }

        World world = WorldApplyIncomingPacketServices.GameWorld;
        if (world == null)
            return null;

        bool hasOrigin = self != null && self.transform != null;
        Vector3 origin = hasOrigin ? self.transform.position : Vector3.zero;
        Entity best = null;
        float bestDistSq = float.MaxValue;

        world.ForEachEntity(entity =>
        {
            if (entity == null || entity.Identity == null || string.IsNullOrEmpty(entity.Identity.Name))
                return;

            if (!string.Equals(entity.Identity.Name, name, StringComparison.OrdinalIgnoreCase))
                return;

            if (!hasOrigin || entity.transform == null)
            {
                if (best == null)
                    best = entity;
                return;
            }

            float dSq = (entity.transform.position - origin).sqrMagnitude;
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                best = entity;
            }
        });

        return best;
    }

    private void OnChatInputFocus(FocusEvent evt)
    {
        if (!_chatInputContainer.ClassListContains("highlighted"))
        {
            _chatInputContainer.AddToClassList("highlighted");
        }

        if (!_chatOpened)
        {
            _chatOpened = true;
        }
    }

    private void OnChatInputBlur(BlurEvent evt)
    {
        if (_chatInputContainer.ClassListContains("highlighted"))
        {
            _chatInputContainer.RemoveFromClassList("highlighted");
        }

        if (_chatOpened)
        {
            _chatOpened = false;
        }
    }

    public void SendChatMessage(ChatTab tab, string text)
    {
        if (tab == null || string.IsNullOrEmpty(text))
            return;

        if (!ChatCommands.TryParseOutgoing(tab.TabId, text, out int chatTypeId, out string message, out string targetName))
            return;

        ChatTypeData data = ChatTypes.GetById(chatTypeId);
        if (data != null)
        {
            ZoneCommands.Send(new RequestSay2Command(data, message, targetName));
        }
    }
}
