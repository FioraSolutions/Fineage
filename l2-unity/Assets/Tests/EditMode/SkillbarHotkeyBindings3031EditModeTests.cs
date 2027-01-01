using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

/// <summary>Interlude row-1 F1–F12 on Win/Linux (#3031); macOS digit row is #3286.</summary>
public sealed class SkillbarHotkeyBindings3031EditModeTests
{
    const string InputsRel = "Scripts/Input/Inputs.inputactions";

    static readonly Regex BindingPathActionRegex = new(
        "\"path\":\\s*\"([^\"]*)\"[^}]*\"groups\":\\s*\"([^\"]*)\"[^}]*\"action\":\\s*\"([^\"]+)\"",
        RegexOptions.Compiled);

    static bool IsInterludeFunctionKeyPath(string path)
    {
        if (string.IsNullOrEmpty(path) || !path.StartsWith("<Keyboard>/f", System.StringComparison.Ordinal))
            return false;
        string suffix = path.Substring("<Keyboard>/f".Length);
        if (suffix.Length == 0 || suffix.Length > 2)
            return false;
        if (!int.TryParse(suffix, out int index))
            return false;
        return index is >= 1 and <= 12;
    }

    struct BoundPath
    {
        public string Path;
        public string Group;
    }

    static Dictionary<string, List<BoundPath>> LoadBindingsByAction()
    {
        string json = File.ReadAllText(Path.Combine(Application.dataPath, InputsRel));
        var map = new Dictionary<string, List<BoundPath>>();
        foreach (Match m in BindingPathActionRegex.Matches(json))
        {
            string path = m.Groups[1].Value;
            string group = m.Groups[2].Value;
            string action = m.Groups[3].Value;
            if (string.IsNullOrEmpty(path) || path == "OneModifier")
                continue;
            if (!map.TryGetValue(action, out List<BoundPath> paths))
            {
                paths = new List<BoundPath>();
                map[action] = paths;
            }
            paths.Add(new BoundPath { Path = path, Group = group });
        }
        return map;
    }

    static bool TryGetBindings(string action, out List<BoundPath> paths) =>
        LoadBindingsByAction().TryGetValue(action, out paths);

    static string WinLinuxPath(string action)
    {
        Assert.IsTrue(TryGetBindings(action, out List<BoundPath> paths), action);
        foreach (BoundPath p in paths)
        {
            if (p.Group == SkillbarHotkeyPlatformDefaults.WinLinuxBindingGroup)
                return p.Path;
        }
        Assert.Fail(action + " missing Win/Linux binding");
        return null;
    }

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

    static SkillbarHotkeyRepeatEngine.FrameInput Hold(double now, int modifier = 0) =>
        new()
        {
            Suppressed = false,
            PressedThisFrame = false,
            ReleasedThisFrame = false,
            IsPressed = true,
            ModifierFingerprint = modifier,
            Now = now,
        };

    [Test]
    public void Row_1_each_slot_has_exactly_one_F_key_in_order_on_Win_Linux()
    {
        for (int slot = 1; slot <= 12; slot++)
        {
            string action = "Shortcut1-" + slot;
            Assert.AreEqual(
                SkillbarHotkeyPlatformDefaults.FunctionKeyKeyboardPath(slot),
                WinLinuxPath(action),
                action + " Win/Linux path");
        }
    }

    [Test]
    public void Each_F1_through_F12_bound_only_to_matching_Shortcut1_slot_in_inputs_file()
    {
        var map = LoadBindingsByAction();
        var fKeyOwners = new Dictionary<string, List<string>>();
        foreach (KeyValuePair<string, List<BoundPath>> kv in map)
        {
            foreach (BoundPath bound in kv.Value)
            {
                if (bound.Group != SkillbarHotkeyPlatformDefaults.WinLinuxBindingGroup)
                    continue;
                if (!IsInterludeFunctionKeyPath(bound.Path))
                    continue;
                if (!fKeyOwners.TryGetValue(bound.Path, out List<string> owners))
                {
                    owners = new List<string>();
                    fKeyOwners[bound.Path] = owners;
                }
                owners.Add(kv.Key);
            }
        }

        for (int slot = 1; slot <= 12; slot++)
        {
            string path = SkillbarHotkeyPlatformDefaults.FunctionKeyKeyboardPath(slot);
            string expectedAction = "Shortcut1-" + slot;
            Assert.IsTrue(fKeyOwners.ContainsKey(path), path + " must be bound in Inputs.inputactions");
            Assert.AreEqual(1, fKeyOwners[path].Count, path + " must have exactly one action");
            Assert.AreEqual(expectedAction, fKeyOwners[path][0]);
        }

        Assert.AreEqual(12, fKeyOwners.Count, "Only F1–F12 may be bound as Win/Linux function keys");
        foreach (KeyValuePair<string, List<string>> kv in fKeyOwners)
        {
            Assert.AreEqual(1, kv.Value.Count, kv.Key + " must map to one action only");
            Assert.IsTrue(kv.Value[0].StartsWith("Shortcut1-", System.StringComparison.Ordinal), kv.Key);
        }
    }

    [Test]
    public void No_shortcut_action_except_row1_osx_uses_number_row_keys()
    {
        var map = LoadBindingsByAction();
        for (int bar = 1; bar <= 5; bar++)
        {
            for (int slot = 1; slot <= 12; slot++)
            {
                string action = "Shortcut" + bar + "-" + slot;
                if (!map.TryGetValue(action, out List<BoundPath> paths))
                    continue;
                foreach (BoundPath bound in paths)
                {
                    if (bar == 1 && bound.Group == SkillbarHotkeyPlatformDefaults.OsxBindingGroup)
                        continue;
                    Assert.IsFalse(
                        bound.Path == SkillbarHotkeyPlatformDefaults.DigitRowKeyboardPath(slot),
                        action + " must not use number-row key " + bound.Path + " (group " + bound.Group + ")");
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
            if (!TryGetBindings(action, out List<BoundPath> paths))
                continue;
            foreach (BoundPath bound in paths)
            {
                Assert.IsFalse(bound.Path.StartsWith("<Keyboard>/f", System.StringComparison.Ordinal),
                    action + " must not bind " + bound.Path + " (row 2 is mouse-only)");
            }
        }
    }

    [Test]
    public void Ctrl_F1_slot_fires()
    {
        const int ctrlFingerprint = 2;
        var state = default(SkillbarHotkeyRepeatEngine.SlotState);
        bool suppressed = SkillbarHotkeyRepeatGate.IsSuppressed(true, false, false, ctrlFingerprint);
        Assert.IsFalse(suppressed);
        var frame = Press(0, ctrlFingerprint);
        frame.Suppressed = suppressed;
        Assert.IsTrue(SkillbarHotkeyRepeatEngine.Advance(ref state, in frame, allowHoldRepeat: true, out bool fire));
        Assert.IsTrue(fire, "Ctrl+F1 must fire row-1 slot 1");
    }

    [Test]
    public void Shift_F1_slot_fires()
    {
        const int shiftFingerprint = 1;
        var state = default(SkillbarHotkeyRepeatEngine.SlotState);
        bool suppressed = SkillbarHotkeyRepeatGate.IsSuppressed(true, false, false, shiftFingerprint);
        var frame = Press(0, shiftFingerprint);
        frame.Suppressed = suppressed;
        Assert.IsTrue(SkillbarHotkeyRepeatEngine.Advance(ref state, in frame, true, out bool fire));
        Assert.IsTrue(fire);
    }

    [Test]
    public void Alt_F1_slot_does_not_fire()
    {
        const int altFingerprint = 4;
        var state = default(SkillbarHotkeyRepeatEngine.SlotState);
        bool suppressed = SkillbarHotkeyRepeatGate.IsSuppressed(true, false, false, altFingerprint);
        Assert.IsTrue(suppressed);
        var frame = Press(0, altFingerprint);
        frame.Suppressed = suppressed;
        Assert.IsFalse(SkillbarHotkeyRepeatEngine.Advance(ref state, in frame, true, out bool fire));
        Assert.IsFalse(fire);
    }

    [Test]
    public void Shift_2_simulated_press_does_not_fire_slot_2()
    {
        const string action = "Shortcut1-2";
        Assert.AreEqual(
            SkillbarHotkeyPlatformDefaults.FunctionKeyKeyboardPath(2),
            WinLinuxPath(action),
            "Win/Linux Shortcut1-2 must stay on F2 so Shift+2 cannot perform the hotbar action");
    }

    [Test]
    public void Chat_open_or_text_field_focused_F1_fires_nothing()
    {
        var stateChat = default(SkillbarHotkeyRepeatEngine.SlotState);
        bool chatSuppressed = SkillbarHotkeyRepeatGate.IsSuppressed(true, chatOpen: true, false, 0);
        var frameChat = Press(0);
        frameChat.Suppressed = chatSuppressed;
        Assert.IsFalse(SkillbarHotkeyRepeatEngine.Advance(ref stateChat, in frameChat, true, out bool fireChat));
        Assert.IsFalse(fireChat);

        var stateText = default(SkillbarHotkeyRepeatEngine.SlotState);
        bool textSuppressed = SkillbarHotkeyRepeatGate.IsSuppressed(true, false, textInputFocused: true, 0);
        var frameText = Press(0);
        frameText.Suppressed = textSuppressed;
        Assert.IsFalse(SkillbarHotkeyRepeatEngine.Advance(ref stateText, in frameText, true, out bool fireText));
        Assert.IsFalse(fireText);
    }

    [Test]
    public void Releasing_Alt_while_holding_F1_does_not_fire_without_new_press()
    {
        var state = default(SkillbarHotkeyRepeatEngine.SlotState);
        var pressWithAlt = Press(0, modifier: SkillbarHotkeyRepeatGate.AltModifierBit);
        pressWithAlt.Suppressed = SkillbarHotkeyRepeatGate.IsSuppressed(
            true, false, false, pressWithAlt.ModifierFingerprint);
        Assert.IsFalse(SkillbarHotkeyRepeatEngine.Advance(ref state, in pressWithAlt, true, out bool onPress));
        Assert.IsFalse(onPress);

        var holdAltReleased = Hold(0.1, modifier: 0);
        holdAltReleased.Suppressed = SkillbarHotkeyRepeatGate.IsSuppressed(
            true, false, false, holdAltReleased.ModifierFingerprint);
        Assert.IsFalse(SkillbarHotkeyRepeatEngine.Advance(ref state, in holdAltReleased, true, out bool afterAltUp));
        Assert.IsFalse(afterAltUp);
    }

    [Test]
    public void Player_shortcuts_wires_shared_IsSuppressed_with_modifiers()
    {
        string helpers = File.ReadAllText(
            Application.dataPath + "/Scripts/Game/ShortCut/PlayerShortcuts.Helpers.cs");
        Assert.That(helpers, Does.Contain("SkillbarHotkeyRepeatGate.IsSuppressed"));
        Assert.That(helpers, Does.Not.Contain("BlocksAltModifier"));
    }
}