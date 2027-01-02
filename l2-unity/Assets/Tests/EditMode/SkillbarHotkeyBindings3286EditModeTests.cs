using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>macOS digit-row vs Windows/Linux F-key defaults (#3286).</summary>
public sealed class SkillbarHotkeyBindings3286EditModeTests
{
    const string InputsRel = "Scripts/Input/Inputs.inputactions";

    static readonly Regex BindingPathActionRegex = new(
        "\"path\":\\s*\"([^\"]*)\"[^}]*\"groups\":\\s*\"([^\"]*)\"[^}]*\"action\":\\s*\"([^\"]+)\"",
        RegexOptions.Compiled);

    static Dictionary<string, List<(string path, string group)>> LoadBindingsByAction()
    {
        string json = File.ReadAllText(Path.Combine(Application.dataPath, InputsRel));
        var map = new Dictionary<string, List<(string, string)>>();
        foreach (Match m in BindingPathActionRegex.Matches(json))
        {
            string path = m.Groups[1].Value;
            string group = m.Groups[2].Value;
            string action = m.Groups[3].Value;
            if (string.IsNullOrEmpty(path) || path == "OneModifier")
                continue;
            if (!map.TryGetValue(action, out var paths))
            {
                paths = new List<(string, string)>();
                map[action] = paths;
            }
            paths.Add((path, group));
        }
        return map;
    }

    [Test]
    public void Platform_defaults_map_slots_to_F_keys_on_Windows_and_digit_row_on_macOS()
    {
        for (int slot = 1; slot <= SkillbarHotkeyPlatformDefaults.SlotCount; slot++)
        {
            Assert.AreEqual(
                SkillbarHotkeyPlatformDefaults.FunctionKeyKeyboardPath(slot),
                SkillbarHotkeyPlatformDefaults.GetKeyboardPath(RuntimePlatform.WindowsEditor, slot));
            Assert.AreEqual(
                SkillbarHotkeyPlatformDefaults.DigitRowKeyboardPath(slot),
                SkillbarHotkeyPlatformDefaults.GetKeyboardPath(RuntimePlatform.OSXPlayer, slot));
        }

        Assert.AreEqual("F11", SkillbarHotkeyPlatformDefaults.GetLabelText(RuntimePlatform.LinuxPlayer, 11));
        Assert.AreEqual("-", SkillbarHotkeyPlatformDefaults.GetLabelText(RuntimePlatform.OSXEditor, 11));
        Assert.AreEqual("=", SkillbarHotkeyPlatformDefaults.GetLabelText(RuntimePlatform.OSXPlayer, 12));
    }

    [Test]
    public void Shortcut1_actions_have_win_linux_F_key_and_osx_digit_bindings()
    {
        var map = LoadBindingsByAction();
        for (int slot = 1; slot <= SkillbarHotkeyPlatformDefaults.SlotCount; slot++)
        {
            string action = "Shortcut1-" + slot;
            Assert.IsTrue(map.ContainsKey(action), action);

            string fPath = SkillbarHotkeyPlatformDefaults.FunctionKeyKeyboardPath(slot);
            string digitPath = SkillbarHotkeyPlatformDefaults.DigitRowKeyboardPath(slot);

            int fCount = 0;
            int digitCount = 0;
            foreach ((string path, string group) in map[action])
            {
                if (path == fPath && group == SkillbarHotkeyPlatformDefaults.WinLinuxBindingGroup)
                    fCount++;
                if (path == digitPath && group == SkillbarHotkeyPlatformDefaults.OsxBindingGroup)
                    digitCount++;
            }

            Assert.AreEqual(1, fCount, action + " F-key binding");
            Assert.AreEqual(1, digitCount, action + " digit-row binding");
        }
    }

    [Test]
    public void Rows_two_and_three_still_never_bind_digit_row_or_function_keys()
    {
        var map = LoadBindingsByAction();
        for (int bar = 2; bar <= 3; bar++)
        {
            for (int slot = 1; slot <= SkillbarHotkeyPlatformDefaults.SlotCount; slot++)
            {
                string action = "Shortcut" + bar + "-" + slot;
                if (!map.TryGetValue(action, out var paths))
                    continue;
                foreach ((string path, string _) in paths)
                {
                    Assert.IsFalse(path.StartsWith("<Keyboard>/f", System.StringComparison.Ordinal), action);
                    Assert.IsFalse(path.StartsWith("<Keyboard>/", System.StringComparison.Ordinal)
                                    && path.Length <= "<Keyboard>/0".Length + 1
                                    && char.IsDigit(path[path.Length - 1]),
                        action + " " + path);
                }
            }
        }
    }

    [Test]
    public void InputManager_applies_row_one_binding_mask_after_setup()
    {
        string lifecycle = File.ReadAllText(Application.dataPath + "/Scripts/Input/InputManager.Lifecycle.cs");
        Assert.That(lifecycle, Does.Contain("SkillbarHotkeyBindingMask.ApplyToShortcutRowOne"));
    }

    [Test]
    public void Row_one_osx_digit_labels_replace_F_textures_in_skillbar_template()
    {
        var root = new VisualElement();
        var cell = new VisualElement { name = "SlotCell1" };
        var fTex = new VisualElement { name = "F1Tex" };
        cell.Add(fTex);
        root.Add(cell);

        SkillbarHotkeyRowLabels.ApplyRowOneLabels(root, RuntimePlatform.OSXEditor, horizontalBar: true);

        Assert.AreEqual(DisplayStyle.None, fTex.style.display.value);
        Label digit = root.Q<Label>("HotkeyDigitLabel1");
        Assert.IsNotNull(digit);
        Assert.AreEqual("1", digit.text);
        Assert.AreEqual(DisplayStyle.Flex, digit.style.display.value);
        Assert.IsTrue(digit.ClassListContains("il-shortcut-digit-tex-h"));
    }

    [Test]
    public void Row_one_windows_keeps_F_textures_without_digit_labels()
    {
        var root = new VisualElement();
        var cell = new VisualElement { name = "SlotCell5" };
        var fTex = new VisualElement { name = "F5Tex" };
        cell.Add(fTex);
        root.Add(cell);

        SkillbarHotkeyRowLabels.ApplyRowOneLabels(root, RuntimePlatform.WindowsEditor, horizontalBar: false);

        Assert.AreEqual(DisplayStyle.Flex, fTex.style.display.value);
        Assert.IsNull(root.Q<Label>("HotkeyDigitLabel5"));
    }
}