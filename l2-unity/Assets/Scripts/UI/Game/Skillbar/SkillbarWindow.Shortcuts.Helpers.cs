using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

public partial class SkillbarWindow
{
    public void RemoveShortcut(int slot)
    {
        int page = slot / PlayerShortcuts.MAXIMUM_SHORTCUTS_PER_BAR;

        _skillbars.ForEach(skillbar =>
        {
            if (skillbar.Page == page)
            {
                skillbar.DeleteShortcut(slot);
            }
        });
    }

    public Shortcut GetShortcutByPosition(int skillbarListPosition)
    {
        PlayerShortcuts ps = Shortcuts;
        if (ps != null)
            return ps.GetShortcutBySlot(skillbarListPosition);

        if (_skillbars == null)
            return null;

        foreach (var skillbar in _skillbars)
        {
            if (skillbar.BarSlots == null)
                continue;
            foreach (var slot in skillbar.BarSlots)
            {
                if (slot.Position == skillbarListPosition && slot.Shortcut != null)
                    return slot.Shortcut;
            }
        }
        return null;
    }

    public List<SkillbarSlot> GetAllSlotsBySkillId(int skillId, int type)
    {
        var matches = new List<SkillbarSlot>();
        if (_skillbars == null)
            return matches;

        foreach (var skillbar in _skillbars)
        {
            if (skillbar.BarSlots == null)
                continue;
            foreach (var slot in skillbar.BarSlots)
            {
                if (slot.Shortcut?.Type == type && slot.Shortcut?.Id == skillId)
                    matches.Add(slot);
            }
        }
        return matches;
    }

    /// <summary>Starts the reuse sweep for every visible slot holding this shortcut (all bars, duplicates).</summary>
    public void ShowCooldown(int skillId, int shortcutType, int reuseDelay)
    {
        if (reuseDelay <= 50)
            return;

        SkillCooldownState.Begin(shortcutType, skillId, reuseDelay, CooldownClock());
        RefreshCooldownOverlays();
    }

    /// <summary>Reuse cancelled or reset early (server reset): clears the sweep on every slot of this shortcut.</summary>
    public void CancelCooldown(int skillId, int shortcutType)
    {
        SkillCooldownState.Cancel(shortcutType, skillId);
        RefreshCooldownOverlays();
    }

    /// <summary>Repaints every slot from the shared clock-driven reuse timeline.</summary>
    public void ReapplyActiveCooldowns()
    {
        RefreshCooldownOverlays();
    }

    public void RefreshCooldownOverlays()
    {
        if (_skillbars == null)
            return;

        if (_cooldownAnimationService == null)
            _cooldownAnimationService = new CooldownAnimationService();

        float now = CooldownClock();
        foreach (var skillbar in _skillbars)
        {
            if (skillbar == null || skillbar.BarSlots == null)
                continue;

            foreach (SkillbarSlot slot in skillbar.BarSlots)
            {
                if (slot == null)
                    continue;

                VisualElement reuse = slot.GetReuseElement();
                if (reuse == null)
                    continue;

                Shortcut shortcut = slot.Shortcut;
                if (shortcut != null
                    && SkillCooldownState.TryGetProgress(shortcut.Type, shortcut.Id, now, out float progress))
                {
                    _cooldownAnimationService.ApplyProgress(reuse, slot.GetRechargeMaskElement(), progress);
                }
                else if (reuse.style.display.value != DisplayStyle.None)
                {
                    _cooldownAnimationService.ClearOverlay(reuse, slot.GetRechargeMaskElement());
                }
            }
        }
    }

    void Update()
    {
        SkillCooldownState.PruneExpiredOncePerFrame();
        if (SkillCooldownState.ActiveCount > 0 || _cooldownOverlayWasActive)
            RefreshCooldownOverlays();
        _cooldownOverlayWasActive = SkillCooldownState.ActiveCount > 0;
    }
}
