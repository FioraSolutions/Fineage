using UnityEngine;
using System.Collections.Generic;

public partial class EquipGear
{
    public void LRHand(ItemInstance item)
    {
        if (item.IsBow())
        {
            if (!GearSlotByIsArrow(ItemSlot.lhand))
            {
                AddGearSlotAssignAlpha(ItemSlot.lhand, item, 0.8f);
            }
        }
        else
        {
            AddGearSlotAssignAlpha(ItemSlot.lhand, item, 0.8f);
        }

        AddGearSlotAssign(ItemSlot.rhand, item);
    }

    public void Legs(ItemInstance item)
    {
        if (GearSlotGetItemSlot(ItemSlot.legs) == ItemSlot.fullarmor)
        {
            AddGearEmptySlot(ItemSlot.chest);
            AddGearEmptySlot(ItemSlot.legs);
        }

        AddGearSlotAssign(ItemSlot.legs, item);
    }

    public void Chest(ItemInstance item)
    {
        if (GearSlotGetItemSlot(ItemSlot.chest) == ItemSlot.fullarmor)
        {
            AddGearEmptySlot(ItemSlot.chest);
            AddGearEmptySlot(ItemSlot.legs);
        }

        AddGearSlotAssign(ItemSlot.chest, item);
    }

    public void HairAll(ItemInstance item)
    {
        AddGearSlotAssign(ItemSlot.hat1, item);
        AddGearSlotAssignAlpha(ItemSlot.hat2, item, 0.8f);
    }

    public void Hat1(ItemInstance item)
    {
        if (GearSlotGetItemSlot(ItemSlot.hat1) == ItemSlot.hairall ||
            GearSlotGetItemSlot(ItemSlot.hat2) == ItemSlot.hairall)
        {
            AddGearEmptySlot(ItemSlot.hat1);
            AddGearEmptySlot(ItemSlot.hat2);
        }

        AddGearSlotAssign(ItemSlot.hat1, item);
    }

    public void Hat2(ItemInstance item)
    {
        if (GearSlotGetItemSlot(ItemSlot.hat1) == ItemSlot.hairall ||
            GearSlotGetItemSlot(ItemSlot.hat2) == ItemSlot.hairall)
        {
            AddGearEmptySlot(ItemSlot.hat1);
            AddGearEmptySlot(ItemSlot.hat2);
        }

        AddGearSlotAssign(ItemSlot.hat2, item);
    }
}
