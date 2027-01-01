using System.Collections.Generic;

public partial class ShopItemEvaluator
{
    public void UpdateWeightBar(DealerWindow dealer, int currentWeight, int maxWeight)
    {
        // Dealer UXML paints fill on WeightGauge (GetWeiBarBg), matching prior behavior.
        float weightRatio = maxWeight > 0 ? (float)currentWeight / maxWeight : 0f;
        L2ResourceBarView.SetFill(
            dealer.GetWeiBarBg(),
            dealer.GetWeiBar(),
            weightRatio);
    }

    public void UpdateAllPrice(List<Product> _listSell)
    {
        if (_dealer.GetProductType() == ProductType.WHDepositList)
        {
            int lines = _listSell?.Count ?? 0;
            int fee = _dealer.WarehouseFeePerLine;
            _dealer.UpdatePrice(lines * fee);
            return;
        }

        _dealer.UpdatePrice(ShopCartTotals.SumUnitPriceTimesCount(_listSell));
    }

    public void UpdateWeight(List<Product> _listSell , int _currentDataWeight , int _maxWeight)
    {
        int addWeight = ShopCartTotals.SumStackWeight(_listSell);
        _dealer.UpdateAllWeight(_currentDataWeight + addWeight, _maxWeight);
    }
}
