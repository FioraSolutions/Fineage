using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

/// <summary>Interlude row-1 F1–F12 defaults, digit row free for chat, Alt-only block (#3031).</summary>
public sealed class SkillbarHotkeyBindings3031EditModeTests
{
    const string InputsRel = "Scripts/Input/Inputs.inputactions";
    static readonly string[] DigitRowPaths =
    {
        "<Keyboard>/1", "<Keyboard>/2", "<Keyboard>/3", "<Keyboard>/4", "<Keyboard>/5",
        "<Keyboard>/6", "<Keyboard>/7", "<Keyboard>/8", "<Keyboard>/9", "<Keyboard>/0",
        "<Keyboard>/minus", "<Keyboard>/equals",
    };

    static readonly Regex BindingPathActionRegex = new(
        "\"path\":\\s*\"([^\"]*)\"[^}]*\"action\":\\s*\"([^\"]+)\"",
        RegexOptions.Compiled);

    static Dictionary<string, List<string>> LoadBindingPathsByAction()
    {
        string json = File.ReadAllText(Path.Combine(Application.dataPath, InputsRel));
        var map = new Dictionary<string, List<string>>();
        foreach (Match m in BindingPathActionRegex.Matches(json))
        {
            string path = m.Groups[1].Value;
            string action = m.Groups[2].Value;
            if (string.IsNullOrEmpty(path))
                continue;
            if (!map.TryGetValue(action, out List<string> paths))
            {
                paths = new List<string>();
                map[action] = paths;
            }
            paths.Add(path);
        }
        return map;
    }

    static bool TryGetPaths(string action, out List<string> paths) =>
        LoadBindingPathsByAction().TryGetValue(action, out paths);

    static SkillbarHotkeyRepeatEngine.FrameInput Press(double now, int modifier = 0) =>
        new()
        {
            Suppressed = false,
            PressedThisFrame = true,
            ReleasedThisFrame = false,
            IsPressed = true,
            ModifierFingerprint = modifier,
            Now = now,
        };

    static bool PlayerShortcutsWouldSuppress(bool chatOpen, bool textFocus, int modifierFingerprint) =>
        SkillbarHotkeyRepeatGate.IsSuppressed(applicationFocused: true, chatOpen, textFocus)
        || SkillbarHotkeyRepeatGate.BlocksAltModifier(modifierFingerprint);

    [Test]
    public void Row_1_each_slot_has_exactly_one_F_key_in_order()
    {
        for (int slot = 1; slot <= 12; slot++)
        {
            string action = "Shortcut1-" + slot;
            Assert.IsTrue(TryGetPaths(action, out List<string> paths), action + " must have a binding");
            Assert.AreEqual(1, paths.Count, action + " must have exactly one binding");
            Assert.AreEqual("<Keyboard>/f" + slot, paths[0], action + " path");
        }
    }

    [Test]
    public void No_shortcut_action_Shortcut1_through_Shortcut5_uses_number_row_keys()
    {
        var map = LoadBindingPathsByAction();
        for (int bar = 1; bar <= 5; bar++)
        {
            for (int slot = 1; slot <= 12; slot++)
            {
                string action = "Shortcut" + bar + "-" + slot;
                if (!map.TryGetValue(action, out List<string> paths))
                    continue;
                foreach (string path in paths)
                {
                    Assert.That(path, Is.Not.AnyOf(DigitRowPaths),
                        action + " must not use number-row key " + path);
                }
            }
        }
    }

    [Test]
    public void Row_2_has_no_F_key_bindings()
    {
        for (int slot = 1; slot <= 12; slot++)
        {
            string action = "Shortcut2-" + slot;
            if (!TryGetPaths(action, out List<string> paths))
                continue;
            foreach (string path in paths)
            {
                Assert.IsFalse(path.StartsWith("<Keyboard>/f", System.StringComparison.Ordinal),
                    action + " must not bind " + path + " (row 2 is mouse-only)");
            }
        }
    }

    [Test]
    public void Ctrl_F1_slot_fires_and_UseSkill_passes_ctrlPressed()
    {
        const int ctrlFingerprint = 2;
        Assert.IsFalse(SkillbarHotkeyRepeatGate.BlocksAltModifier(ctrlFingerprint));

        var state = default(SkillbarHotkeyRepeatEngine.SlotState);
        bool suppressed = PlayerShortcutsWouldSuppress(chatOpen: false, textFocus: false, ctrlFingerprint);
        var frame = Press(0, ctrlFingerprint);
        frame.Suppressed = suppressed;
        Assert.IsTrue(SkillbarHotkeyRepeatEngine.Advance(ref state, in frame, allowHoldRepeat: true, out bool fire));
        Assert.IsTrue(fire, "Ctrl+F1 must fire row-1 slot 1");

        string helpers = File.ReadAllText(
            Application.dataPath + "/Scripts/Game/Action/PlayerActions.Helpers.cs");
        int useSkillStart = helpers.IndexOf("public void UseSkill", System.StringComparison.Ordinal);
        Assert.GreaterOrEqual(useSkillStart, 0);
        int methodEnd = helpers.IndexOf('}', useSkillStart);
        string useSkillBody = helpers.Substring(useSkillStart, methodEnd - useSkillStart);
        Assert.That(useSkillBody, Does.Contain("GameCtrl.AsInt"),
            "UseSkill must pass GameCtrl.AsInt as ctrlPressed on RequestMagicSkillUseCommand");
        Assert.That(useSkillBody, Does.Contain("RequestMagicSkillUseCommand"));
    }

    [Test]
    public void Shift_F1_slot_fires()
    {
        const int shiftFingerprint = 1;
        Assert.IsFalse(SkillbarHotkeyRepeatGate.BlocksAltModifier(shiftFingerprint));

        var state = default(SkillbarHotkeyRepeatEngine.SlotState);
        bool suppressed = PlayerShortcutsWouldSuppress(false, false, shiftFingerprint);
        var frame = Press(0, shiftFingerprint);
        frame.Suppressed = suppressed;
        Assert.IsTrue(SkillbarHotkeyRepeatEngine.Advance(ref state, in frame, true, out bool fire));
        Assert.IsTrue(fire);
    }

    [Test]
    public void Alt_F1_slot_does_not_fire()
    {
        const int altFingerprint = 4;
        Assert.IsTrue(SkillbarHotkeyRepeatGate.BlocksAltModifier(altFingerprint));

        var state = default(SkillbarHotkeyRepeatEngine.SlotState);
        bool suppressed = PlayerShortcutsWouldSuppress(false, false, altFingerprint);
        var frame = Press(0, altFingerprint);
        frame.Suppressed = suppressed;
        Assert.IsFalse(SkillbarHotkeyRepeatEngine.Advance(ref state, in frame, true, out bool fire));
        Assert.IsFalse(fire);
    }

    [Test]
    public void Shift_2_simulated_press_does_not_fire_slot_2()
    {
        const string action = "Shortcut1-2";
        bool digitTwoStillBound = TryGetPaths(action, out List<string> paths)
                                  && paths.Contains("<Keyboard>/2");

        if (digitTwoStillBound)
        {
            var state = default(SkillbarHotkeyRepeatEngine.SlotState);
            bool suppressed = PlayerShortcutsWouldSuppress(false, false, modifierFingerprint: 1);
            var frame = Press(0, 1);
            frame.Suppressed = suppressed;
            SkillbarHotkeyRepeatEngine.Advance(ref state, in frame, true, out bool fire);
            Assert.IsFalse(fire, "Shift+2 must not fire shortcut slot 2");
        }

        Assert.IsFalse(digitTwoStillBound,
            "Shortcut1-2 must not bind digit 2 so Shift+2 cannot perform the hotbar action");
    }

    [Test]
    public void Chat_open_or_text_field_focused_F1_fires_nothing()
    {
        const int altFingerprint = 0;
        var stateChat = default(SkillbarHotkeyRepeatEngine.SlotState);
        bool chatSuppressed = PlayerShortcutsWouldSuppress(chatOpen: true, textFocus: false, altFingerprint);
        var frameChat = Press(0);
        frameChat.Suppressed = chatSuppressed;
        Assert.IsFalse(SkillbarHotkeyRepeatEngine.Advance(ref stateChat, in frameChat, true, out bool fireChat));
        Assert.IsFalse(fireChat);

        var stateText = default(SkillbarHotkeyRepeatEngine.SlotState);
        bool textSuppressed = PlayerShortcutsWouldSuppress(false, textFocus: true, altFingerprint);
        var frameText = Press(0);
        frameText.Suppressed = textSuppressed;
        Assert.IsFalse(SkillbarHotkeyRepeatEngine.Advance(ref stateText, in frameText, true, out bool fireText));
        Assert.IsFalse(fireText);
    }

    [Test]
    public void Player_shortcuts_wires_alt_modifier_block()
    {
        string helpers = File.ReadAllText(
            Application.dataPath + "/Scripts/Game/ShortCut/PlayerShortcuts.Helpers.cs");
        Assert.That(helpers, Does.Contain("SkillbarHotkeyRepeatGate.BlocksAltModifier"));
    }
}