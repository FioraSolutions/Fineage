using System;
using static L2Slot;
using UnityEngine;

/// <summary>
/// Interlude shop/private-store quantity caps and prompts (<c>ShopWnd.uc</c> / <c>PrivateShopWnd.uc</c> DialogShow 6, systemmsg 72).
/// </summary>
public static class ShopQuantityLimits
{
    /// <summary><c>GetSystemMessage(72)</c> — "How many of your $s1(s) do you wish to move?".</summary>
    public const int SystemMsgMoveQuantity = 72;

    /// <summary>Unlimited merchant rows use Count=1 display; qty dialog max matches zone grant ceiling.</summary>
    public const int MerchantStackableMax = 2_000_000_000;

    /// <summary>
    /// Max count for the stack-quantity dialog. Player inventory commits always cap at the row stack;
    /// merchant BUY tops use <see cref="MerchantStackableMax"/> for stackable etc items with display count 1.
    /// </summary>
    public static int MaxForTransfer(SlotType slot, Product source, ProductType windowType, bool modifySell)
    {
        if (source == null)
            return 1;

        bool fromPlayerBag =
            slot == SlotType.PriceSell
            && modifySell
            && (windowType == ProductType.SELL || windowType == ProductType.PrivateStoreManageSell);

        if (fromPlayerBag)
            return Math.Max(1, source.Count);

        if (source.Count > 1)
            return source.Count;

        if (source.GetConsumeCategory() != ConsumeCategory.Normal)
            return MerchantStackableMax;

        return 1;
    }

    public static string MoveQuantityPrompt(Product source)
    {
        if (source == null)
        {
            Debug.LogError("[Shop] MoveQuantityPrompt: source product is null.");
            return InterludeSystemMsgFormat.Format(SystemMsgMoveQuantity, "?");
        }

        string name = source.GetName();
        if (name.StartsWith("[item ", StringComparison.Ordinal))
            Debug.LogError("[Shop] MoveQuantityPrompt: missing ItemNameTable row for itemId=" + source.ItemId);

        return InterludeSystemMsgFormat.Format(SystemMsgMoveQuantity, name);
    }
}