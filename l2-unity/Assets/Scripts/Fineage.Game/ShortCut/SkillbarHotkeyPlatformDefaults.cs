using System;
using UnityEngine;

/// <summary>
/// Default skillbar row-1 hotkeys: F1–F12 on Windows/Linux (#3031), digit row on macOS (#3286).
/// </summary>
public static class SkillbarHotkeyPlatformDefaults
{
    public const string OsxBindingGroup = "SkillbarBindOsx";
    public const string WinLinuxBindingGroup = "SkillbarBindWinLinux";

    public const int SlotCount = 12;

    static readonly string[] DigitRowKeyboardPaths =
    {
        "<Keyboard>/1", "<Keyboard>/2", "<Keyboard>/3", "<Keyboard>/4", "<Keyboard>/5",
        "<Keyboard>/6", "<Keyboard>/7", "<Keyboard>/8", "<Keyboard>/9", "<Keyboard>/0",
        "<Keyboard>/minus", "<Keyboard>/equals",
    };

    public static bool UsesDigitRowDefaults(RuntimePlatform platform) =>
        platform is RuntimePlatform.OSXEditor or RuntimePlatform.OSXPlayer;

    public static string ResolveBindingGroup(RuntimePlatform platform) =>
        UsesDigitRowDefaults(platform) ? OsxBindingGroup : WinLinuxBindingGroup;

    public static string GetKeyboardPath(RuntimePlatform platform, int slotOneBased)
    {
        if (slotOneBased < 1 || slotOneBased > SlotCount)
            throw new ArgumentOutOfRangeException(nameof(slotOneBased));

        if (UsesDigitRowDefaults(platform))
            return DigitRowKeyboardPaths[slotOneBased - 1];

        return "<Keyboard>/f" + slotOneBased;
    }

    /// <summary>Text shown on row-1 hotkey hint (F-key art on Win/Linux, digit labels on macOS).</summary>
    public static string GetLabelText(RuntimePlatform platform, int slotOneBased)
    {
        if (slotOneBased < 1 || slotOneBased > SlotCount)
            throw new ArgumentOutOfRangeException(nameof(slotOneBased));

        if (!UsesDigitRowDefaults(platform))
            return "F" + slotOneBased;

        return slotOneBased switch
        {
            10 => "0",
            11 => "-",
            12 => "=",
            _ => slotOneBased.ToString(),
        };
    }

    public static string DigitRowKeyboardPath(int slotOneBased) =>
        DigitRowKeyboardPaths[slotOneBased - 1];

    public static string FunctionKeyKeyboardPath(int slotOneBased) =>
        "<Keyboard>/f" + slotOneBased;
}