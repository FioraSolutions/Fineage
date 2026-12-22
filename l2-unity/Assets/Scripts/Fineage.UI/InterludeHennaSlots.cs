using UnityEngine.UIElements;

/// <summary>
/// Interlude Henna (Dye) slot availability by class transfer tier (#2462):
/// starter (0th) and 1st-class characters have 2 dye slots; 2nd-class (lvl 40+) and 3rd-class
/// characters unlock the 3rd dye slot.
/// </summary>
public static class InterludeHennaSlots
{
    public const int BaseSlotCount = 2;
    public const int SecondClassSlotCount = 3;

    public static int MaxSlotsForClass(int classId)
    {
        if (classId >= 88 && classId <= 118)
            return SecondClassSlotCount;

        switch (classId)
        {
            // Human 2nd class
            case 2: case 3: case 5: case 6: case 8: case 9:
            case 12: case 13: case 14: case 16: case 17:
            // Elf 2nd class
            case 20: case 21: case 23: case 24:
            case 27: case 28: case 30:
            // Dark Elf 2nd class
            case 33: case 34: case 36: case 37:
            case 40: case 41: case 43:
            // Orc 2nd class
            case 46: case 48: case 51: case 52:
            // Dwarf 2nd class
            case 55: case 57:
                return SecondClassSlotCount;
            default:
                return BaseSlotCount;
        }
    }

    public static void ApplySlotVisibility(VisualElement root, int classId)
    {
        if (root == null)
            return;

        int maxSlots = MaxSlotsForClass(classId);
        SetSlotVisible(root.Q("Henna1"), maxSlots >= 1);
        SetSlotVisible(root.Q("Henna2"), maxSlots >= 2);
        SetSlotVisible(root.Q("Henna3"), maxSlots >= 3);
    }

    static void SetSlotVisible(VisualElement slot, bool visible)
    {
        if (slot != null)
            slot.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
