using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Row-1 shortcut slot key hints: Interlude F textures or macOS digit row (#3286).</summary>
public static class SkillbarHotkeyRowLabels
{
    public static void ApplyRowOneLabels(VisualElement root, RuntimePlatform platform, bool horizontalBar)
    {
        if (root == null)
            return;

        bool showDigitLabels = SkillbarHotkeyPlatformDefaults.UsesDigitRowDefaults(platform);
        string orientClass = horizontalBar ? "il-shortcut-digit-tex-h" : "il-shortcut-digit-tex-v";

        for (int slot = 1; slot <= SkillbarHotkeyPlatformDefaults.SlotCount; slot++)
        {
            VisualElement fTex = root.Q("F" + slot + "Tex");
            if (fTex != null)
                fTex.style.display = showDigitLabels ? DisplayStyle.None : DisplayStyle.Flex;

            Label digit = root.Q<Label>("HotkeyDigitLabel" + slot);
            if (!showDigitLabels)
            {
                if (digit != null)
                    digit.style.display = DisplayStyle.None;
                continue;
            }

            string text = SkillbarHotkeyPlatformDefaults.GetLabelText(platform, slot);
            if (digit == null)
            {
                digit = new Label(text)
                {
                    name = "HotkeyDigitLabel" + slot,
                    pickingMode = PickingMode.Ignore,
                };
                digit.AddToClassList("il-shortcut-digit-tex");
                digit.AddToClassList(orientClass);
                VisualElement cell = root.Q("SlotCell" + slot);
                if (cell == null)
                    continue;
                cell.Add(digit);
            }
            else
            {
                digit.text = text;
                digit.style.display = DisplayStyle.Flex;
            }
        }
    }
}