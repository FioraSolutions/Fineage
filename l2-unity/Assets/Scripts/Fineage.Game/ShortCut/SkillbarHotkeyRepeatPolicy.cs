using System;

/// <summary>
/// Which shortcut kinds may hold-repeat (#2568). Toggle skills, toggle actions, and shot
/// shortcuts only fire on the initial KeyDown so auras and auto-shot state cannot flicker.
/// </summary>
public static class SkillbarHotkeyRepeatPolicy
{
    public static bool AllowHoldRepeat(
        Shortcut shortcut,
        Func<int, int, bool> isToggleSkill,
        Func<int, bool> isShotItem)
    {
        if (shortcut == null)
            return false;

        switch (shortcut.Type)
        {
            case Shortcut.TYPE_SKILL:
                return isToggleSkill == null || !isToggleSkill(shortcut.Id, shortcut.Level);
            case Shortcut.TYPE_ACTION:
                return !IsToggleAction((ActionType)shortcut.Id);
            case Shortcut.TYPE_ITEM:
            {
                if (isShotItem == null)
                    return true;
                int itemId = shortcut.Level > 0 ? shortcut.Level : shortcut.Id;
                return !isShotItem(itemId);
            }
            default:
                return true;
        }
    }

    public static bool IsToggleAction(ActionType action) =>
        action == ActionType.Sit || action == ActionType.WalkRun;
}