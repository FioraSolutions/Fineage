public enum ProductType
{
    BUY,
    SELL,
    WEAR,
    WHDepositList,
    PackageSendableList,
    WHWithdrawList,
    BUY_SEED,
    /// <summary>Browse another player's sell store; cart commits <c>RequestPrivateStoreBuy</c>.</summary>
    PrivateStorePurchase,
    /// <summary>Sell into another player's buy store; cart commits <c>RequestPrivateStoreSellTo</c>.</summary>
    PrivateStoreSellTo,
    /// <summary>Open a personal buy store; cart commits <c>SetPrivateStoreBuy</c>.</summary>
    PrivateStoreManageBuy,
    /// <summary>Open a personal sell store; cart commits <c>SetPrivateStoreSell</c>.</summary>
    PrivateStoreManageSell,
    NONE
}
