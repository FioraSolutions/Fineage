using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static L2Slot;
using Debug = UnityEngine.Debug;
using VContainer;

public partial class DealerWindow
{
    private void AskStackQuantity(Product source, SlotType slot, List<Product> listServer, int position)
    {
        RefreshOpacity(0.7f);
        RefreshSelectData(listServer, position, slot);

        int dialogId = slot == SlotType.PriceSell
            ? DialogBoxIds.ShopTopToBottom
            : DialogBoxIds.ShopBottomToTop;
        int max = ShopQuantityLimits.MaxForTransfer(slot, source, _productType, _isModifySell);
        string prompt = ShopQuantityLimits.MoveQuantityPrompt(source);

        DialogBoxWindow dialog = DialogBoxPacketServices.Ensure();
        bool asked = dialog.ShowNumberPad(
            dialogId,
            max,
            prompt,
            (_, count) =>
            {
                RefreshOpacity(1f);
                if (count > 0)
                    MoveРЎellElseQuantitySelected(slot, listServer, position, count);
            },
            _ => UseCloseInParentWindow());

        if (!asked)
        {
            Debug.LogWarning(
                "[Shop] quantity dialog not shown for itemId="
                + source.ItemId
                + " (DialogBox busy).");
            UseCloseInParentWindow();
        }
    }

    private void UseCloseInParentWindow()
    {
       RefreshOpacity(1);
    }

    public void MoveРЎellElseQuantitySelected(SlotType type, List<Product> listServer, int position , int selectCount)
    {
        if (selectCount <= 0)
            return;

        if (_productType == ProductType.PrivateStoreManageBuy && type == SlotType.PriceSell)
        {
            MaybePromptManageBuyPrice(type, listServer, position, selectCount);
            return;
        }

        if (type == SlotType.PriceBuy)
        {
            if (_listSell == null) return;
            if (!IsIndexValid(_listSell, position)) return;

            Product source = _listSell[position];

            _tradeItemMover.MovePanelPriceBuy(selectCount, source, _isModifySell, position);

        }
        else if (type == SlotType.PriceSell)
        {
            if (!IsIndexValid(listServer, position)) return;
            Product source = listServer[position];
            if (source == null) return;

            _tradeItemMover.MovePanelPriceSell(selectCount, source, _isModifySell, position, listServer);

        }
    }

    public bool IsIndexValid(List<Product> _listSell, int index)
    {
        return index >= 0 && index < _listSell.Count;
    }
}
