using static L2Slot;

public partial class DealerWindow
{
    void HandleDealerUpButton()
    {
        if (_tabBuy == null || _listSell == null)
            return;

        if (!TryGetSelectedCatalogIndex(_tabBuy, out int position))
            return;

        if (!IsIndexValid(_listSell, position))
            return;

        MoveРЎellElsePriceType(SlotType.PriceBuy, _listBuy, position);
    }

    void HandleDealerDownButton()
    {
        if (_tabSell == null || _listBuy == null)
            return;

        if (!TryGetSelectedCatalogIndex(_tabSell, out int position))
            return;

        if (!IsIndexValid(_listBuy, position))
            return;

        Product source = _listBuy[position];
        if (source == null || source.ItemId <= 0)
            return;

        MoveРЎellElsePriceType(SlotType.PriceSell, _listBuy, position);
    }

    static bool TryGetSelectedCatalogIndex(InventoryTab tab, out int position)
    {
        position = -1;
        if (tab == null)
            return false;

        position = tab.SelectedSlotIndex;
        return position >= 0;
    }
}