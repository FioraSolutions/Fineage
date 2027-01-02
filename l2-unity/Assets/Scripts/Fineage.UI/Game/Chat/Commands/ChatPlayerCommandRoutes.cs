using System;

public enum ChatPlayerCommandRouteKind
{
    None = 0,
    ActionUse = 1,
    UserCommand = 2,
    TargetByName = 3,
    TargetNext = 4,
    Attack = 5,
    AttackForce = 6,
    Pickup = 7,
    Assist = 8,
    PartyInvite = 9,
    PartyLeave = 10,
    PartyDismiss = 11,
    Trade = 12,
    FriendInvite = 13,
    FriendList = 14,
    FriendDelete = 15,
    Block = 16,
    Unblock = 17,
    BlockList = 18,
    AllBlock = 19,
    AllUnblock = 20,
    DwarvenManufacture = 21,
    GeneralManufacture = 22,
    Evaluate = 23
}

public readonly struct ChatPlayerCommandRoute
{
    public ChatPlayerCommandRouteKind Kind { get; }
    public int CommandId { get; }
    public int ActionId { get; }
    public int BlockType { get; }
    public string Argument { get; }

    public ChatPlayerCommandRoute(
        ChatPlayerCommandRouteKind kind,
        int commandId,
        string argument,
        int actionId = -1,
        int blockType = -1)
    {
        Kind = kind;
        CommandId = commandId;
        Argument = argument ?? string.Empty;
        ActionId = actionId;
        BlockType = blockType;
    }
}

/// <summary>
/// Routes parsed Interlude player slash commands (<see cref="PlayerCommandData"/>) to their
/// client action, dedicated social/combat packet, or server <c>RequestBypassUserCmd</c>.
/// </summary>
public static class ChatPlayerCommandRoutes
{
    // Matches Fineage.Protocol.FriendProtocol block request types.
    public const int BlockTypeAdd = 0;
    public const int BlockTypeRemove = 1;
    public const int BlockTypeList = 2;
    public const int BlockTypeAllOn = 3;
    public const int BlockTypeAllOff = 4;

    /// <summary>
    /// Returns true when chat must call <see cref="PlayerActions.UseAction"/> (→ <see cref="InterludeRequestActionUse"/>)
    /// instead of sending <c>RequestUserCommand</c>.
    /// </summary>
    public static bool TryGetRequestActionUseId(PlayerCommandData command, out int actionId)
    {
        actionId = -1;
        if (command == null)
            return false;

        if (!InterludeActionChatCommands.TryResolveActionId(command.Command, out actionId))
            return false;

        if (!InterludeActionCatalog.TryGet(actionId, out InterludeActionCatalog.Entry entry))
        {
            throw new InvalidOperationException(
                "[Chat] " + command.Command + " maps to RequestActionUse actionId=" + actionId +
                " but ActionWnd catalog has no row for that id (StreamingAssets/" +
                InterludeActionNameFile.RelativePath + ").");
        }

        bool isSitStand = actionId == (int)ActionType.Sit;
        bool isWalkRun = actionId == (int)ActionType.WalkRun;
        if (!isSitStand && !isWalkRun && entry.WireKind != InterludeActionWireKind.Social)
            return false;

        return true;
    }

    public static ChatPlayerCommandRoute Resolve(PlayerCommandData command, string argument)
    {
        if (command == null)
            return new ChatPlayerCommandRoute(ChatPlayerCommandRouteKind.None, -1, string.Empty);

        string arg = argument != null ? argument.Trim() : string.Empty;

        if (TryGetRequestActionUseId(command, out int actionId))
        {
            return new ChatPlayerCommandRoute(
                ChatPlayerCommandRouteKind.ActionUse,
                command.Id,
                arg,
                actionId: actionId);
        }

        switch (command.Type)
        {
            case PlayerCommand.TARGET:
                return new ChatPlayerCommandRoute(ChatPlayerCommandRouteKind.TargetByName, command.Id, arg);
            case PlayerCommand.TARGETNEXT:
                return new ChatPlayerCommandRoute(ChatPlayerCommandRouteKind.TargetNext, command.Id, arg);
            case PlayerCommand.ATTACK:
            case PlayerCommand.ATTACKSTAND:
                return new ChatPlayerCommandRoute(ChatPlayerCommandRouteKind.Attack, command.Id, arg);
            case PlayerCommand.ATTACKFORCE:
                return new ChatPlayerCommandRoute(ChatPlayerCommandRouteKind.AttackForce, command.Id, arg);
            case PlayerCommand.PICKUP:
                return new ChatPlayerCommandRoute(ChatPlayerCommandRouteKind.Pickup, command.Id, arg);
            case PlayerCommand.ASSIST:
                return new ChatPlayerCommandRoute(ChatPlayerCommandRouteKind.Assist, command.Id, arg);
            case PlayerCommand.INVITE:
                return new ChatPlayerCommandRoute(ChatPlayerCommandRouteKind.PartyInvite, command.Id, arg);
            case PlayerCommand.LEAVE:
                return new ChatPlayerCommandRoute(ChatPlayerCommandRouteKind.PartyLeave, command.Id, arg);
            case PlayerCommand.DISMISS:
                return new ChatPlayerCommandRoute(ChatPlayerCommandRouteKind.PartyDismiss, command.Id, arg);
            case PlayerCommand.TRADE:
                return new ChatPlayerCommandRoute(ChatPlayerCommandRouteKind.Trade, command.Id, arg);
            case PlayerCommand.FRIENDINVITE:
                return new ChatPlayerCommandRoute(ChatPlayerCommandRouteKind.FriendInvite, command.Id, arg);
            case PlayerCommand.FRIENDLIST:
                return new ChatPlayerCommandRoute(ChatPlayerCommandRouteKind.FriendList, command.Id, arg);
            case PlayerCommand.FRIENDDEL:
                return new ChatPlayerCommandRoute(ChatPlayerCommandRouteKind.FriendDelete, command.Id, arg);
            case PlayerCommand.BLOCK:
                return new ChatPlayerCommandRoute(ChatPlayerCommandRouteKind.Block, command.Id, arg, blockType: BlockTypeAdd);
            case PlayerCommand.UNBLOCK:
                return new ChatPlayerCommandRoute(ChatPlayerCommandRouteKind.Unblock, command.Id, arg, blockType: BlockTypeRemove);
            case PlayerCommand.BLOCKLIST:
                return new ChatPlayerCommandRoute(ChatPlayerCommandRouteKind.BlockList, command.Id, arg, blockType: BlockTypeList);
            case PlayerCommand.ALLBLOCK:
                return new ChatPlayerCommandRoute(ChatPlayerCommandRouteKind.AllBlock, command.Id, arg, blockType: BlockTypeAllOn);
            case PlayerCommand.ALLUNBLOCK:
                return new ChatPlayerCommandRoute(ChatPlayerCommandRouteKind.AllUnblock, command.Id, arg, blockType: BlockTypeAllOff);
            case PlayerCommand.DWARVENMANUFACTURE:
                return new ChatPlayerCommandRoute(ChatPlayerCommandRouteKind.DwarvenManufacture, command.Id, arg);
            case PlayerCommand.GENERALMANUFACTURE:
                return new ChatPlayerCommandRoute(ChatPlayerCommandRouteKind.GeneralManufacture, command.Id, arg);
            case PlayerCommand.EVALUATE:
                return new ChatPlayerCommandRoute(ChatPlayerCommandRouteKind.Evaluate, command.Id, arg);
            default:
                return new ChatPlayerCommandRoute(ChatPlayerCommandRouteKind.UserCommand, command.Id, arg);
        }
    }
}
