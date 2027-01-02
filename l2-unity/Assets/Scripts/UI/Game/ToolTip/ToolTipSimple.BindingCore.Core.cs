using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static L2Slot;

public partial class ToolTipSimple
{
    private void AddData(string[] ids, TemplateContainer template)
    {
        int position = Int32.Parse(ids[0]);
        int type = Int32.Parse(ids[1]);

        switch (type)
        {
            case (int)SlotType.PriceSell:
                Product productSell = ToolTipManager.GetInstance().FindProductInSellList(position);
                SetSimpleSingleToolTip(productSell, template);
                break;

            case (int)SlotType.PriceBuy:
                Product productBuy = ToolTipManager.GetInstance().FindProductInBuyList(position);
                SetSimpleSingleToolTip(productBuy, template);
                break;

            case (int)SlotType.Inventory:
                ItemInstance itemInstance = InventoryPacketServices.Window.GetItemByPosition(position);
                SetSimpleItemSingleToolTip(itemInstance, template);
                break;
            case (int)SlotType.Enchant:
                ItemInstance itemEnchant = ItemEnchantPacketServices.Enchant.GetItemByPosition(position);
                SetSimpleItemSingleToolTip(itemEnchant, template);
                break;
            case (int)SlotType.Multisell:
                ItemInstance itemMultisell = MultiSellPacketServices.MultiSell.GetItemByPosition(position);
                SetSimpleItemSingleToolTip(itemMultisell, template);
                break;
            case (int)SlotType.Recipe:
                ItemInstance recipeInstance = CraftPacketServices.RecipeBook.GetRecipeInstanceByPosition(position);
                SetSimpleItemSingleToolTip(recipeInstance, template);
                break;
            case (int)SlotType.RecipeCraftItem:
                ItemInstance requiredItem = CraftPacketServices.Crafting.GetRequiredInstanceByPosition(position);
                SetSimpleRequireditemToolTip(requiredItem, template);
                break;
            case (int)SlotType.SkillWindow:
                int skillId = position;
                SkillInstance skillInstance = SkillLearnPacketServices.SkillList.GetSkillInstanceBySkillId(skillId);
                SetSkillToolTip(skillInstance, template);
                break;
            case (int)SlotType.SkillBar:
                Shortcut skillbarInstance = ShortcutPacketServices.Shortcuts != null
                    ? ShortcutPacketServices.Shortcuts.GetShortcutBySlot(position)
                    : SkillbarPacketServices.Skillbar?.GetShortcutByPosition(position);
                SetSimpleItemSingleToolTip(skillbarInstance, template);
                break;
            case (int)SlotType.BuffPanel:
                SkillInstance instance = AuxiliaryGameUIPacketServices.Buffer.GetCellByPosition(position);
                SetBuffPanelToolTip(instance, template, position);
                break;
            case (int)SlotType.Gear:
                SetSimpleItemSingleToolTip(GetGearTooltipItem(
                    InventoryPacketServices.Window != null ? InventoryPacketServices.Window.GetGearPosition(position) : null), template);
                break;
        }
    }

    private void SetBuffPanelToolTip(SkillInstance instance, TemplateContainer template, int trayPosition)
    {
        if (instance == null || instance.SkillID <= 0)
        {
            _windowEle.style.display = DisplayStyle.None;
            _showToolTip.Hide(null);
            return;
        }

        float buffTimeLeft = AuxiliaryGameUIPacketServices.Buffer.GetLeftTimeByPosition(trayPosition);
        AbnormalStatusTooltipBinder.Bind(
            template,
            instance.SkillID,
            instance.Level,
            buffTimeLeft,
            ResolveSysString,
            TablePacketServices.SkillNames,
            BuffRemainingTimeFormatter.ResolveSecondsSuffix());
        _buffTooltipTemplate = template;
        _buffHoverSkillId = instance.SkillID;
    }
}
