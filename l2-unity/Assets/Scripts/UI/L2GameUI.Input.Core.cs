using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

public partial class L2GameUI
{
    public void EnableMouse()
    {
        if (!_mouseEnabled)
        {
            _mouseEnabled = true;
#if UNITY_STANDALONE_WIN
            NativeFunctions.SetCursorPos(_lastMousePosition.X, _lastMousePosition.Y);
#endif
        }
    }

    public void DisableMouse()
    {
        if (_mouseEnabled)
        {
#if UNITY_STANDALONE_WIN
            NativeFunctions.GetCursorPos(out _lastMousePosition);
#endif
            _mouseEnabled = false;
        }
    }

    public void CheckUIInputs()
    {
        InputManager input = ControllerPacketServices.Input;
        if (input == null)
            return;

        if (input.OpenCharacerStatus)
        {
            if (HudCorePacketServices.CharacterInfo != null)
            {
                HudCorePacketServices.CharacterInfo.ToggleHideWindow();
            }
        }

        if (input.OpenInventory)
        {
            if (InventoryPacketServices.Window != null)
            {
                InventoryPacketServices.Window.ToggleHideWindowManual();
            }
        }

        if (input.OpenSystemMenu)
        {
            if (SystemUIPacketServices.Menu != null)
            {
                SystemUIPacketServices.Menu.ToggleHideWindow();
            }
        }

        if (input.OpenCommunityBoard)
            SystemMenuCommands.OnCommunityHotkey();

        if (input.OpenMacro)
            SystemMenuCommands.OnMacroHotkey();

        if (input.OpenActions)
        {
            if (HudCorePacketServices.Action != null)
            {
                HudCorePacketServices.Action.ToggleHideWindow();
            }
        }

        if (input.OpenMap)
        {
            if (HudCorePacketServices.Map != null)
                HudCorePacketServices.Map.ToggleHideWindow();
        }

        if (input.OpenClan)
        {
            ClanWindow clan = ClanPacketServices.Clan;
            if (clan != null)
                clan.ToggleHideWindow();
        }

        if (input.OpenQuestJournal)
        {
            CharacterInfoWindow main = HudCorePacketServices.CharacterInfo;
            if (main == null)
                Debug.LogError("[L2GameUI] OpenQuestJournal: CharacterInfoWindow (MainWnd) is not bound; quest tab cannot open.");
            else
                main.ToggleQuestJournal();
        }

        if (input.CloseWindow)
            OnEscape();
    }

    /// <summary>
    /// Mobius <c>RequestTargetCanceld</c> (0x37) carries what Escape means on the original client, and the client does
    /// the same chain in the same order:
    /// <list type="number">
    /// <item>close the chat input / the topmost window — Escape never cancels a cast behind an open window;</item>
    /// <item>a cast in flight is aborted (<c>player.abortCast()</c>): cast bar, cast clip and the server's pending hit
    /// all end together in <see cref="MagicSkillPresentation.ReleaseCastChannel"/>;</item>
    /// <item>otherwise a selected target is dropped (<c>player.setTarget(null)</c>);</item>
    /// <item>with nothing left to cancel, the system menu toggles.</item>
    /// </list>
    /// The cast branch sends the same opcode the server expects, so the zone aborts authoritatively instead of the
    /// client only stopping its own animation (which used to desync cast and hit).
    /// </summary>
    void OnEscape()
    {
        if (OptionWndToggle.EscapeClosedThisFrame)
            return;

        if (OptionWndToggle.TryCancelOpen())
            return;

        if (MessagePacketServices.Chat != null && MessagePacketServices.Chat.ChatOpened)
        {
            MessagePacketServices.Chat.CloseChat(false);
            return;
        }

        if (_openedWindows != null && _openedWindows.Count > 0)
        {
            _openedWindows[_openedWindows.Count - 1].HideWindow();
            return;
        }

        if (IsCasting())
        {
            MagicSkillPresentation.AbortLocalCast();
            ZoneCommands.Send(new RequestTargetCanceldCommand());
            return;
        }

        TargetManager targets = ControllerPacketServices.Targets;
        if (targets != null && targets.CurrentTargetObjectId > 0)
        {
            // ClearTarget sends the same RequestTargetCanceld and drops selection locally; the zone answers with
            // TargetUnselected, which clears its own selection.
            targets.ClearTarget();
            return;
        }

        if (SystemUIPacketServices.Menu != null)
            SystemUIPacketServices.Menu.ToggleHideWindow();
    }

    /// <summary>Cast is still presented: the rooted window and/or the cast animation channel is held.</summary>
    static bool IsCasting() => MagicSkillPresentation.IsLocalCasting;
}
