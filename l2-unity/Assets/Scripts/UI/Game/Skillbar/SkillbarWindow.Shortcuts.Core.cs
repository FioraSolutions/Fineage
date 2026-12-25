using System.Collections.Generic;

public partial class SkillbarWindow
{
    public void UpdateAllShortcuts()
    {
        UpdateAllShortcuts(Shortcuts?.Shortcuts);
    }

    public void UpdateAllShortcuts(List<Shortcut> shortcuts)
    {
        if (_skillbars == null || !IsReady)
            return;

        StopAllSlotCooldownCoroutines();
        _skillbars.ForEach(skillbar => skillbar.ResetShortcuts());

        if (shortcuts != null)
        {
            shortcuts.ForEach(shortcut => UpdateBarShortcut(shortcut));
        }

        ReapplyActiveCooldowns();
    }

    private void UpdateBarShortcut(Shortcut shortcut)
    {
        if (shortcut.Slot < PlayerShortcuts.MAXIMUM_SHORTCUTS_PER_BAR)
        {
            _skillbars.ForEach(skillbar =>
            {
                if (skillbar.Page == shortcut.Page)
                {
                    skillbar.UpdateShortcut(shortcut, shortcut.Slot);
                }
            });
        }
    }

    public void AddShortcut(Shortcut shortcut)
    {
        if (!IsReady)
            return;
        UpdateBarShortcut(shortcut);
        ReapplyActiveCooldowns();
    }

    public void RefreshAutoShotMarks()
    {
        if (_skillbars == null)
            return;
        _skillbars.ForEach(skillbar => skillbar.RefreshSlotMarks());
    }
}
