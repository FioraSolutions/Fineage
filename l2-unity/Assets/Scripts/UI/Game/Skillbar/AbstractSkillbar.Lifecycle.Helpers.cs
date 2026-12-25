using System.Collections.Generic;
using UnityEngine.UIElements;

public abstract partial class AbstractSkillbar
{
    public void ChangePage(int page)
    {
        _page = NormalizePage(page);
        UpdatePageLabel();
        ResetShortcuts();
    }

    public void ResetShortcuts()
    {
        if (_barSlots != null)
        {
            foreach (SkillbarSlot slot in _barSlots)
            {
                slot.ClearManipulators();
            }
            _barSlots.Clear();
        }

        _barSlots = new List<SkillbarSlot>();

        for (int i = 0; i < _slotAnchors.Count; i++)
        {
            CreateSlot(i);
        }
    }

    private void CreateSlot(int position)
    {
        VisualElement anchor = _slotAnchors[position];
        if (anchor == null)
            return;

        // Clear only SlotAnchor children; F1Tex..F12Tex are siblings so slot numbers stay visible.
        anchor.Clear();

        VisualTreeAsset slotTemplate = SkillbarPacketServices.Skillbar?.BarSlotTemplate;
        if (slotTemplate == null)
            return;

        VisualElement slotElement = slotTemplate.Instantiate()[0];
        anchor.Add(slotElement);

        SkillbarSlot slot = new SkillbarSlot(
            slotElement,
            _page * PlayerShortcuts.MAXIMUM_SHORTCUTS_PER_BAR + position,
            _skillbarIndex,
            position);
        _barSlots.Add(slot);
    }
}
