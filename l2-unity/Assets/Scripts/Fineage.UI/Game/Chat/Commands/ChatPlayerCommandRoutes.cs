using System;

/// <summary>
/// Chat slash commands that are the slash form of an ActionWnd row (Interlude <c>ActionName</c> desc and
/// <c>(/cmd)</c> in name) must use the same <c>RequestActionUse</c> path as the ActionWnd button — not
/// <c>RequestUserCommand</c>. Party, location, and other server user commands keep the user-command path.
/// </summary>
public static class ChatPlayerCommandRoutes
{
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
        if (!isSitStand && entry.WireKind != InterludeActionWireKind.Social)
            return false;

        return true;
    }
}