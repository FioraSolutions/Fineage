using System;

using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using VContainer;

public partial class PlayerShortcuts : MonoBehaviour
{
    private void Update()
    {
        if (_shortcuts == null)
        {
            return;
        }

        VerifySkillbarInputs();
    }

    private void VerifySkillbarInputs()
    {
        InputManager input = Input;
        if (input == null || input.SkillbarPressedThisFrame == null)
            return;

        ChatWindow chat = MessagePacketServices.Chat;
        L2GameUI gameUi = SystemUIPacketServices.Ui;
        int modifierFingerprint = InputManager.SkillbarModifierFingerprint();
        bool suppressed = SkillbarHotkeyRepeatGate.IsSuppressed(
            Application.isFocused,
            chat != null && chat.ChatOpened,
            gameUi != null && gameUi.HasTextInputFocus(),
            modifierFingerprint);

        double now = Time.unscaledTimeAsDouble;

        foreach (Shortcut shortcut in _shortcuts.Values)
        {
            if (shortcut.Slot < 0 || shortcut.Slot >= SkillbarHotkeyRepeatEngine.SlotCount)
                continue;

            for (int bar = 0; bar < _pageMap.Length; bar++)
            {
                if (_pageMap[bar] != shortcut.Page)
                    continue;

                var frame = new SkillbarHotkeyRepeatEngine.FrameInput
                {
                    Suppressed = suppressed,
                    PressedThisFrame = input.SkillbarPressedThisFrame[bar, shortcut.Slot],
                    ReleasedThisFrame = input.SkillbarReleasedThisFrame[bar, shortcut.Slot],
                    IsPressed = input.SkillbarHeld[bar, shortcut.Slot],
                    ModifierFingerprint = modifierFingerprint,
                    Now = now,
                };

                bool allowRepeat = SkillbarHotkeyRepeatPolicy.AllowHoldRepeat(
                    shortcut, SkillToggleRules.IsToggle, NetAutoShot.IsShotItem);
                ref SkillbarHotkeyRepeatEngine.SlotState state = ref _hotkeyRepeat[bar, shortcut.Slot];
                if (SkillbarHotkeyRepeatEngine.Advance(ref state, in frame, allowRepeat, out bool fire) && fire)
                {
                    input.SkillbarInputs[bar, shortcut.Slot] = true;
                    UseShortcut(shortcut);
                }
            }
        }
    }

    public string GetKeybindForShortcut(int skillbarId, int slot)
    {
        InputManager input = Input;
        if (input == null)
            return string.Empty;
        InputAction action = input.SkillbarActions[skillbarId, slot];
        return action.GetBindingDisplayString(0).ToUpper();
    }

    public void UseShortcut(Shortcut shortcut)
    {
        // Debug.LogWarning($"Use shortcut {shortcut.Page * MAXIMUM_SHORTCUTS_PER_BAR + shortcut.Slot}.");
        switch (shortcut.Type)
        {
            case Shortcut.TYPE_ITEM:
            {
                PlayerInventory inventory = Inventory;
                if (inventory == null)
                    break;

                // Left click / hotkey: use the item once (Mobius UseItem). Auto-shot is right-click only.
                // Level carries the template itemId so a restacked shot can still be resolved.
                ItemInstance item = inventory.FindByAllInventory(shortcut.Id);
                if (item == null && shortcut.Level > 0)
                    item = inventory.GetItemByItemId(shortcut.Level);
                inventory.UseItem(item != null ? item.ObjectId : shortcut.Id, true);
                break;
            }
            case Shortcut.TYPE_ACTION:
                PlayerActions actions = Actions;
                if (actions != null)
                    actions.UseAction((ActionType)shortcut.Id);
                break;
            case Shortcut.TYPE_SKILL:
                PlayerActions skillActions = Actions;
                if (skillActions != null)
                    skillActions.UseSkill(shortcut.Id);
                break;
            default:
                break;
        }
    }

    /// <summary>Stops hold-repeat on every skillbar slot bound to <paramref name="skillId"/> until the key is released.</summary>
    public void SuppressSkillHoldRepeat(int skillId)
    {
        if (_shortcuts == null || _pageMap == null || skillId <= 0)
            return;

        foreach (Shortcut shortcut in _shortcuts.Values)
        {
            if (shortcut.Type != Shortcut.TYPE_SKILL || shortcut.Id != skillId)
                continue;
            if (shortcut.Slot < 0 || shortcut.Slot >= SkillbarHotkeyRepeatEngine.SlotCount)
                continue;

            for (int bar = 0; bar < _pageMap.Length; bar++)
            {
                if (_pageMap[bar] != shortcut.Page)
                    continue;
                SkillbarHotkeyRepeatEngine.SuppressUntilRelease(ref _hotkeyRepeat[bar, shortcut.Slot]);
            }
        }
    }
}

/// <summary>
/// Wires <see cref="SkillActivationRejectionTracker"/> between outgoing UseSkill, incoming MagicSkillUse,
/// and incoming Zone Reject: stops hold-repeat on explicit skill rejections and returns a stale
/// PHYSICAL_SKILLS / MAGIC_SKILLS state (with no live server cast lease) to idle so fresh input works immediately.
/// </summary>
public static class SkillActivationGate
{
    public static readonly SkillActivationRejectionTracker Tracker = new SkillActivationRejectionTracker();

    public static void OnRequested(int skillId)
    {
        Tracker.OnRequested(skillId);
    }

    public static void OnAccepted(int skillId)
    {
        Tracker.OnAccepted(skillId);
    }

    /// <summary>Mobius ActionFailed (empty payload): unlock without a coded Reject or movement change.</summary>
    public static void OnActionFailed()
    {
        if (!Tracker.TryConsumeActionFailed(out int rejectedSkillId, out bool isLatestAttempt))
            return;

        ShortcutPacketServices.Shortcuts?.SuppressSkillHoldRepeat(rejectedSkillId);

        if (!isLatestAttempt)
            return;

        PlayerStateMachine fsm = PlayerStatePacketServices.PlayerState;
        if (fsm != null
            && !CastLease.IsHeld
            && (fsm.State == PlayerState.PHYSICAL_SKILLS || fsm.State == PlayerState.MAGIC_SKILLS))
        {
            fsm.ChangeIntention(Intention.INTENTION_IDLE);
        }
    }

    public static void OnReject(string code)
    {
        if (!Tracker.TryConsumeRejection(code, out int rejectedSkillId, out bool isLatestAttempt))
            return;

        ShortcutPacketServices.Shortcuts?.SuppressSkillHoldRepeat(rejectedSkillId);

        // Only return a stale PHYSICAL_SKILLS / MAGIC_SKILLS state to idle when this rejection matches the
        // latest attempt (no newer skill request is still pending) and no live server cast lease is held.
        if (!isLatestAttempt)
            return;

        PlayerStateMachine fsm = PlayerStatePacketServices.PlayerState;
        if (fsm != null
            && !CastLease.IsHeld
            && (fsm.State == PlayerState.PHYSICAL_SKILLS || fsm.State == PlayerState.MAGIC_SKILLS))
        {
            fsm.ChangeIntention(Intention.INTENTION_IDLE);
        }
    }

    public static void Reset()
    {
        Tracker.Reset();
    }
}
