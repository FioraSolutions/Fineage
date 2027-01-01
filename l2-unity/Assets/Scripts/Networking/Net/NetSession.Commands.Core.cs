using System;
using System.Threading.Tasks;
using Fineage.Net.Contract;
using System.Collections.Concurrent;
using UnityEngine;

public sealed partial class NetSession
{
    public Task SendMove(int destX, int destY, int destZ) =>
        ConnectionHealth.BlocksActions ? DropStalled("MoveInput") : ObserveSend("MoveInput", () => _commandSender.SendMoveAsync(destX, destY, destZ));

    public Task SendSelectTarget(int targetObjectId) =>
        _commandSender.SendSelectTargetAsync(targetObjectId);

    public Task SendAttackRequest(int targetObjectId, bool forced) =>
        ConnectionHealth.BlocksActions
            ? DropStalled("AttackRequest")
            : ObserveSend("AttackRequest", () =>
            {
                OutboundAttackRequestTracker.NoteOutbound(targetObjectId, forced);
                return _commandSender.SendAttackRequestAsync(targetObjectId, forced);
            });

    public Task SendPickupRequest(int groundObjectId) =>
        ConnectionHealth.BlocksActions ? DropStalled("PickupRequest") : ObserveSend("PickupRequest", () => _commandSender.SendPickupRequestAsync(groundObjectId));

    public Task SendDropItemRequest(int objectId, int count, int x, int y, int z) =>
        _commandSender.SendDropItemRequestAsync(objectId, count, x, y, z);

    public Task SendDestroyItemRequest(int objectId, int count) =>
        _commandSender.SendDestroyItemRequestAsync(objectId, count);

    public Task SendCrystallizeItemRequest(int objectId, int count) =>
        _commandSender.SendCrystallizeItemRequestAsync(objectId, count);

    public Task SendUseItem(int objectId) =>
        _commandSender.SendUseItemAsync(objectId);

    public Task SendRequestAutoSoulShot(int itemId, bool enabled) =>
        _commandSender.SendRequestAutoSoulShotAsync(itemId, enabled);

    public Task SendUnequipItem(int paperdollSlot) =>
        _commandSender.SendUnequipItemAsync(paperdollSlot);

    public Task SendRequestItemList() =>
        _commandSender.SendRequestItemListAsync();

    public Task SendShortCutReg(int type, int worldSlot, int id, int level) =>
        _commandSender.SendShortCutRegAsync(type, worldSlot, id, level);

    public Task SendShortCutDel(int worldSlot) =>
        _commandSender.SendShortCutDelAsync(worldSlot);

    public Task SendActionUse(int actionId, bool ctrlPressed = false, bool shiftPressed = false) =>
        ConnectionHealth.BlocksActions ? DropStalled("RequestActionUse") : ObserveSend("RequestActionUse", () => _commandSender.SendActionUseAsync(actionId, ctrlPressed, shiftPressed));

    public Task SendValidatePosition(int x, int y, int z, int heading) =>
        _commandSender.SendValidatePositionAsync(x, y, z, heading);

    public Task SendAppearing() =>
        _commandSender.SendAppearingAsync();

    public Task SendSay(string text, int chatType, string target = "") =>
        _commandSender.SendSayAsync(text, chatType, target);

    public Task SendUseSkill(int skillId, int targetObjectId, bool ctrlPressed) =>
        ConnectionHealth.BlocksActions ? DropStalled("UseSkill") : ObserveSend("UseSkill", () => _commandSender.SendUseSkillAsync(skillId, targetObjectId, ctrlPressed));

    /// <summary>EditMode seam: observes gameplay sends that passed the stalled-link gate.</summary>
    internal static System.Action<string> OutboundObserverForTests;

    static Task ObserveSend(string what, System.Func<Task> send)
    {
        OutboundObserverForTests?.Invoke(what);
        return send();
    }

    static Task DropStalled(string what)
    {
        Debug.Log("[ConnHealth] " + what + " dropped: connection " + ConnectionHealth.State);
        return Task.CompletedTask;
    }

    public Task SendRestartRequest() =>
        _commandSender.SendRestartRequestAsync();

    public Task SendReviveRequest(int action) =>
        _commandSender.SendReviveRequestAsync(action);

    public Task SendRequestAcquireSkillInfo(int skillId, int level, int skillType) =>
        _commandSender.SendRequestAcquireSkillInfoAsync(skillId, level, skillType);

    public Task SendRequestAcquireSkill(int skillId, int level, int skillType) =>
        _commandSender.SendRequestAcquireSkillAsync(skillId, level, skillType);

    public Task SendEnchantRequest(int scrollObjectId) =>
        _commandSender.SendEnchantRequestAsync(scrollObjectId);

    public Task SendEnchantConfirm(int targetObjectId) =>
        _commandSender.SendEnchantConfirmAsync(targetObjectId);

    public Task SendEnchantCancel() =>
        _commandSender.SendEnchantCancelAsync();

    public Task SendNpcTalk(int npcObjectId) =>
        _commandSender.SendNpcTalkAsync(npcObjectId);

    public Task SendBypassRequest(int npcObjectId, string command) =>
        _commandSender.SendBypassRequestAsync(npcObjectId, command);
}
