using UnityEngine;

/// <summary>
/// The arithmetic of <c>TradeWnd.InvenWeight</c> (<c>NCInvenWeightWnd</c>), kept out of the window so the
/// retail formulas are pinned by a test instead of only by the plate.
/// <para>
/// <c>TradeWnd.uc HandleTradeAddItem</c> moves the readout by <c>ItemNum * Weight</c>: MyList
/// <c>ReduceWeight</c> (our pieces leave the bag), OtherList <c>AddWeight</c> (the partner's pieces come in).
/// <c>Clear</c> resets both counters with <c>ZeroWeight</c>, so a new exchange starts from the real bag load.
/// </para>
/// </summary>
public static class TradeLoad
{
    /// <summary><c>ItemNum * Weight</c> for one offer row. A stack of 50 weighs fifty pieces, not one.</summary>
    public static long ItemWeight(int count, int weight) => (long)count * weight;

    /// <summary>The load the counter shows: the bag minus what we offered plus what the partner offered.</summary>
    public static long Current(long bagWeight, long ownOfferWeight, long partnerOfferWeight) =>
        bagWeight - ownOfferWeight + partnerOfferWeight;

    /// <summary>The percentage <c>NCInvenWeightWnd</c> prints, clamped to 0..100 like the retail gauge.</summary>
    public static int Percent(long current, long maxWeight)
    {
        if (maxWeight <= 0)
            return 0;

        long percent = current * 100L / maxWeight;
        return (int)Mathf.Clamp(percent, 0L, 100L);
    }
}
