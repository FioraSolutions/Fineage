/// <summary>
/// Which shortcut kinds may hold-repeat (#2568). Toggle skills, toggle actions, and shot
/// shortcuts only fire on the initial KeyDown so auras and auto-shot state cannot flicker.
/// </summary>
public static class SkillbarHotkeyRepeatPolicy
{
    public static bool AllowHoldRepeat(Shortcut shortcut)
    {
        if (shortcut == null)
            return false;

        switch (shortcut.Type)
        {
            case Shortcut.TYPE_SKILL:
                return !SkillToggleRules.IsToggle(shortcut.Id, shortcut.Level);
            case Shortcut.TYPE_ACTION:
                return !IsToggleAction((ActionType)shortcut.Id);
            case Shortcut.TYPE_ITEM:
            {
                int itemId = shortcut.Level > 0 ? shortcut.Level : shortcut.Id;
                return !NetAutoShot.IsShotItem(itemId);
            }
            default:
                return true;
        }
    }

    static bool IsToggleAction(ActionType action) =>
        action == ActionType.Sit || action == ActionType.WalkRun;
}