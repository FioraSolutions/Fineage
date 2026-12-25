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

    public void ShowCooldown(int skillId, int shortcutType, int reuseDelay)
    {
        if (reuseDelay <= 50)
            return;

        float now = CooldownClock();
        _cooldownEndTimes[(shortcutType, skillId)] = now + (reuseDelay / 1000f);

        List<SkillbarSlot> matchingSlots = GetAllSlotsBySkillId(skillId, shortcutType);
        foreach (SkillbarSlot slot in matchingSlots)
        {
            StartCooldownOnSlot(slot, reuseDelay);
        }
    }

    public void ReapplyActiveCooldowns()
    {
        if (_cooldownEndTimes.Count == 0 || _skillbars == null)
            return;

        float now = CooldownClock();
        List<(int type, int id)> expired = null;

        foreach (var kv in _cooldownEndTimes)
        {
            float remainingSec = kv.Value - now;
            if (remainingSec <= 0.05f)
            {
                if (expired == null) expired = new List<(int, int)>();
                expired.Add(kv.Key);
                continue;
            }

            float remainingMs = remainingSec * 1000f;
            List<SkillbarSlot> matchingSlots = GetAllSlotsBySkillId(kv.Key.id, kv.Key.type);
            foreach (SkillbarSlot slot in matchingSlots)
            {
                StartCooldownOnSlot(slot, remainingMs);
            }
        }

        if (expired != null)
        {
            foreach (var key in expired)
                _cooldownEndTimes.Remove(key);
        }
    }

    private void StartCooldownOnSlot(SkillbarSlot slot, float durationMs)
    {
        if (slot == null)
            return;

        if (_slotCooldownCoroutines.TryGetValue(slot, out Coroutine existing) && existing != null)
            StopCoroutine(existing);

        VisualElement reuse = slot.GetReuseElement();
        VisualElement mask = slot.GetRechargeMaskElement();
        if (reuse == null)
            return;

        if (Application.isPlaying)
        {
            if (_cooldownAnimationService == null)
                _cooldownAnimationService = new CooldownAnimationService();
            _slotCooldownCoroutines[slot] = StartCoroutine(
                _cooldownAnimationService.CooldownCoroutine(reuse, mask, durationMs));
        }
        else
        {
            // EditMode test path: display reuse overlay synchronously so cooldown visibility is verifiable.
            reuse.style.display = DisplayStyle.Flex;
            reuse.style.opacity = 1f;
        }
    }

    private void StopAllSlotCooldownCoroutines()
    {
        if (Application.isPlaying)
        {
            foreach (var kv in _slotCooldownCoroutines)
            {
                if (kv.Value != null)
                    StopCoroutine(kv.Value);
            }
        }
        _slotCooldownCoroutines.Clear();
    }
}
