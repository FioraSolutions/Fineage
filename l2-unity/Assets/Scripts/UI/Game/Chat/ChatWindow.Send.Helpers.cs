using System;
using UnityEngine.UIElements;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

public partial class ChatWindow
{
    /// <summary>
    /// Retail: a slash command that is the slash form of an ActionWnd action (/sit, /stand, /socialhello …) is the
    /// same action as the ActionWnd button and leaves as <c>RequestActionUse</c>. Only rows whose ActionWnd wire kind
    /// is the sit/stand toggle or a social gesture are taken here; other player commands (party, /loc …) keep going
    /// to the server as user commands.
    /// </summary>
    static bool TryRunActionUseFromChat(PlayerCommandData command)
    {
        if (command == null)
            return false;

        if (!InterludeActionChatCommands.TryResolveActionId(command.Command, out int actionId))
            return false;

        if (!InterludeActionCatalog.TryGet(actionId, out InterludeActionCatalog.Entry entry))
            return false;

        bool isSitStand = actionId == (int)ActionType.Sit;
        if (!isSitStand && entry.WireKind != InterludeActionWireKind.Social)
            return false;

        PlayerActions actions = ShortcutPacketServices.Actions;
        if (actions == null)
        {
            Debug.LogError(
                "[Chat] " + command.Command + " → RequestActionUse actionId=" + actionId +
                " not sent: PlayerActions not bound.");
            return true;
        }

        actions.UseAction((ActionType)actionId);
        return true;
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
        ChatTypeData data = ChatTypes.GetById(tab.TabId);
        if (data != null)
        {
            bool whisper = text[0] == '"';

            if (whisper)
            {
                text = text.Substring(1);

                int spaceIndex = text.IndexOf(' ');
                if (spaceIndex <= 0)
                    return;

                string targetName = text.Substring(0, spaceIndex);
                string message = text.Substring(spaceIndex + 1);

                ZoneCommands.Send(new RequestSay2Command(ChatTypes.GetById(2), message, targetName));
                // Debug.Log("whisper chat: sending to :" + targetName + " message: " + message);
            }
            else
            {
                ZoneCommands.Send(new RequestSay2Command(data, text, ""));
            }
        }
        else
        {
            // Debug.Log("SendChatMessage : Incorrect data for tab :" + tab.TabId);
        }
    }
}
