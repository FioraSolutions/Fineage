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
    private void MoveРЎellElsePriceType(SlotType type , List<Product> listServer, int position)
    {

        if (type == SlotType.PriceBuy)
        {

            if (_listSell == null) return;
            if (!IsIndexValid(_listSell, position)) return;

            Product source = _listSell[position];

            if (source.Count > 1 || source.GetConsumeCategory() != ConsumeCategory.Normal)
            {
                AskStackQuantity(source, type, listServer, position);
            }
            else
            {
                source.SetCount(1);
                _tradeItemMover.MovingBuyWithRemoval(GetShopTransferMode(), source, position);
            }


        }
        else if (type == SlotType.PriceSell)
        {
            if (!IsIndexValid(listServer, position)) return;
            Product source = listServer[position];

            if (source == null) return;

            if (source.Count > 1 || source.GetConsumeCategory() != ConsumeCategory.Normal)
            {
                AskStackQuantity(source, type, listServer, position);
            }
            else
            {
                if (_productType == ProductType.PrivateStoreManageBuy)
                {
                    MaybePromptManageBuyPrice(SlotType.PriceSell, listServer, position, 1);
                }
                else
                {
                    source.SetCount(1);
                    _listSell = _tradeItemMover.MovingSellWithRemoval(
                        GetShopTransferMode(),
                        _listSell,
                        source,
                        listServer,
                        position);
                }
            }
        }
    }

    private void RefreshSelectData(List<Product> listServer , int position , SlotType type)
    {
        _listServer = listServer;
        _position = position;
        _type = type;
    }
}