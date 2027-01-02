using Fineage.Net.Contract;
using UnityEngine;
using System;

public sealed partial class FineageZoneTransport
{
    bool TrySendWorldCommands(INetworkCommand command)
    {
        MoveToCommand netMove = command as MoveToCommand;
        if (netMove != null)
        {
            QuestTutorialClientEvents.TryFireByTrigger(InterludeTutorialClientEventTrigger.PlayerMoved);
            SendMove(netMove.From, netMove.To);
            return true;
        }

        ClickActionCommand netAction = command as ClickActionCommand;
        if (netAction != null)
        {
            World world = WorldApplyIncomingPacketServices.GameWorld;
            if (world != null)
            {
                Entity clicked = world.GetEntityNoLockSync(netAction.ObjectId);
                if (clicked is ItemEntity)
                {
                    Session.SendPickupRequest(netAction.ObjectId);
                    return true;
                }

                // Mobius NpcAction: the first click only setTarget. The second click (already the
                // target) talks or attacks. Out of canInteract becomes a run, not a local "too far".
                PlayerEntity self = DomainPacketServices.LocalPlayer;
                bool alreadySelected = self != null && self.TargetId == netAction.ObjectId;
                Session.SendSelectTarget(netAction.ObjectId);
                if (!alreadySelected)
                    return true;

                TargetManager attackTargets = ControllerPacketServices.Targets;
                bool forceAttack = netAction.ForceAttackWire ||
                    (attackTargets != null && attackTargets.IsAttackTargetSet());
                if (clicked.Identity != null
                    && NetDoorSession.IsLiveDoorObject(clicked.Identity.Id)
                    && !forceAttack
                    && !EntityInteraction.IsAttackable(clicked))
                {
                    DoorPlayerOperate.RequestToggle(clicked.Identity.Id);
                    return true;
                }

                if (EntityInteraction.ShouldTalkOnClick(clicked, forceAttack))
                {
                    Session.SendNpcTalk(netAction.ObjectId);
                    return true;
                }

                if (forceAttack || EntityInteraction.IsAttackable(clicked))
                    Session.SendAttackRequest(netAction.ObjectId, netAction.ForceAttackWire);
                return true;
            }

            Session.SendSelectTarget(netAction.ObjectId);
            return true;
        }

        ZonePickupRequestCommand netPickup = command as ZonePickupRequestCommand;
        if (netPickup != null)
        {
            Session.SendPickupRequest(netPickup.GroundObjectId);
            return true;
        }

        RequestDropItemCommand netDrop = command as RequestDropItemCommand;
        if (netDrop != null)
        {
            Session.SendDropItemRequest(
                netDrop.ObjectId, netDrop.Count, netDrop.X, netDrop.Y, netDrop.Z);
            return true;
        }

        // Mobius RequestDestroyItem: the trash basket. It shares nothing with a drop, so it needs its own opcode.
        RequestDestroyItemCommand netDestroy = command as RequestDestroyItemCommand;
        if (netDestroy != null)
        {
            Session.SendDestroyItemRequest(netDestroy.ObjectId, netDestroy.Count);
            return true;
        }

        RequestCrystallizeItemCommand netCrystallize = command as RequestCrystallizeItemCommand;
        if (netCrystallize != null)
        {
            Session.SendCrystallizeItemRequest(netCrystallize.ObjectId, netCrystallize.Count);
            return true;
        }

        // Mobius enchant window: the scroll click, the roll, and cancel are their own opcodes.
        RequestEnchantItemCommand netEnchant = command as RequestEnchantItemCommand;
        if (netEnchant != null)
        {
            if (netEnchant.ObjectId > 0)
                Session.SendEnchantRequest(netEnchant.ObjectId);
            else
                Session.SendEnchantCancel();
            return true;
        }

        ZoneEnchantConfirmCommand netEnchantConfirm = command as ZoneEnchantConfirmCommand;
        if (netEnchantConfirm != null)
        {
            if (netEnchantConfirm.TargetObjectId > 0)
                Session.SendEnchantConfirm(netEnchantConfirm.TargetObjectId);
            return true;
        }

        UseItemCommand netUse = command as UseItemCommand;
        if (netUse != null)
        {
            Session.SendUseItem(netUse.ObjectId);
            return true;
        }

        // Mobius RequestAutoSoulShot: the hotbar right-click toggle for soulshots / spiritshots.
        RequestAutoSoulShotCommand netAutoShot = command as RequestAutoSoulShotCommand;
        if (netAutoShot != null)
        {
            if (netAutoShot.ItemId > 0)
                Session.SendRequestAutoSoulShot(netAutoShot.ItemId, netAutoShot.Enabled);
            return true;
        }

        UnequipItemCommand netUnequip = command as UnequipItemCommand;
        if (netUnequip != null)
        {
            Session.SendUnequipItem(netUnequip.PaperdollSlot);
            return true;
        }

        RequestItemListCommand netItemList = command as RequestItemListCommand;
        if (netItemList != null)
        {
            Session.SendRequestItemList();
            return true;
        }

        RequestShortCutRegCommand netShortCutReg = command as RequestShortCutRegCommand;
        if (netShortCutReg != null)
        {
            Session.SendShortCutReg(
                netShortCutReg.TypeId, netShortCutReg.WorldSlot, netShortCutReg.Id, netShortCutReg.Level);
            return true;
        }

        RequestShortCutDelCommand netShortCutDel = command as RequestShortCutDelCommand;
        if (netShortCutDel != null)
        {
            Session.SendShortCutDel(netShortCutDel.WorldSlot);
            return true;
        }

        ValidatePositionCommand netValidate = command as ValidatePositionCommand;
        if (netValidate != null)
        {
            Vector3 l2 = VectorUtils.ConvertPosUnityToL2j(new Vector3(netValidate.X, netValidate.Y, netValidate.Z));
            Session.SendValidatePosition(
                Mathf.RoundToInt(l2.x),
                Mathf.RoundToInt(l2.y),
                Mathf.RoundToInt(l2.z),
                netValidate.Heading);
            return true;
        }

        if (command is AppearingCommand)
        {
            Session.SendAppearing();
            return true;
        }

        return false;
    }
}

