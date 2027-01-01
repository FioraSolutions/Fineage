using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

public partial class L2SlotManager
{
    private void DestroyRecipe()
    {
        if (_hoverSlot == null || _draggedSlot == null)
            return;

        TradingSlot sourceSlot = (TradingSlot)_draggedSlot;
        RecipeBookWindow book = CraftPacketServices.RecipeBook;
        if (book == null)
        {
            UnityEngine.Debug.LogError("[Craft] Recipe destroy: RecipeBookWindow is not bound.");
            return;
        }

        int position = sourceSlot.Position;
        int recipeIdMk = book.GetRecipeIdByPosition(position);
        ItemInstance recipeScroll = book.GetRecipeInstanceByPosition(position);
        string displayName = CraftRecipeBookUi.ResolveRecipeDestroyDisplayName(recipeScroll, recipeIdMk);
        CraftRecipeBookUi.ConfirmDestroy(recipeIdMk, displayName);
    }

    private void HandleSkillbarDrag()
    {
        if (SkillbarPacketServices.Skillbar.Locked)
        {
            return;
        }

        if (_hoverSlot == null)
        {
            if (!SystemUIPacketServices.Ui.MouseOverUI)
            {
                RemoveSkillbarSlot();
            }

            return;
        }

        switch (_hoverSlot.Type)
        {
            case SlotType.SkillBar:
                MoveSkillbarSlot();
                break;
            case SlotType.Enchant:
                int oldSlot = _draggedSlot.Id;
                int newSlot = _hoverSlot.Id;
                // Debug.LogWarning($"Moving skillbar enchant from slot {oldSlot} to slot {newSlot}.");
                break;
            default:
                if (!SystemUIPacketServices.Ui.MouseOverUI)
                {
                    RemoveSkillbarSlot();
                }
                break;
        }
    }

    private bool IsValidDrag() => _draggedSlot != null && (_hoverSlot != null || !SystemUIPacketServices.Ui.MouseOverUI);

    private bool IsSameSlot() => _draggedSlot != null && _hoverSlot != null && _draggedSlot.Position == _hoverSlot.Position && _draggedSlot.Type == _hoverSlot.Type;

    private bool IsItemGear(ItemCategory category)
    {
        return category == ItemCategory.Weapon
            || category == ItemCategory.ShieldArmor
            || category == ItemCategory.Jewel;
    }

    private void Unequip()
    {
        // Unequip logic
        GearSlot slot = (GearSlot)_draggedSlot;
        // Debug.Log($"Unequip {slot.Id}.");
        slot.UseItem();
    }

    private void Equip()
    {
        // Equip logic
        InventorySlot slot = (InventorySlot)_draggedSlot;
        // Debug.Log($"Equip {slot.Id}.");
        slot.UseItem();
    }
}
