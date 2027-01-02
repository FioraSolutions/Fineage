using System.Collections.Generic;
using System.IO;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;

/// <summary>Private-store manage-sell dealer and TX row mapping (Refs #3007).</summary>
public sealed class PrivateStoreSellFlowEditModeTests
{
    static Product Row(int objId, int itemId, int count, int price, int enchant = 0)
    {
        return new Product(0, objId, count, (int)EnumType2.TYPE2_OTHER, 0, 0, enchant, price, itemId);
    }

    [Test]
    public void Transfer_mode_manage_sell_consumes_bag()
    {
        Assert.AreEqual(
            ShopTransferMode.PlayerBagCommit,
            ShopPanelTransfer.ResolveMode(ProductType.PrivateStoreManageSell, isModifySell: true));
    }

    [Test]
    public void Manage_sell_rows_carry_inventory_object_id()
    {
        var cart = new List<Product> { Row(801, 57, 4, 12), Row(802, 4039, 1, 100, 3) };
        PrivateStoreSellRowNet[] rows = PrivateStoreCartRows.ToManageSellRows(cart);
        Assert.AreEqual(2, rows.Length);
        Assert.AreEqual(801, rows[0].InventoryObjectId);
        Assert.AreEqual(57, rows[0].ItemId);
        Assert.AreEqual(4, rows[0].Count);
        Assert.AreEqual(12, rows[0].Price);
        Assert.AreEqual(3, rows[1].EnchantLevel);
    }

    [Test]
    public void SetPrivateStoreSell_payload_carries_message_packaged_and_rows()
    {
        var row = new PrivateStoreSellRowNet { InventoryObjectId = 3, ItemId = 57, Count = 1, Price = 5 };
        var encoded = NetCodec.EncodeSetPrivateStoreSell(new SetPrivateStoreSellNetMsg
        {
            Message = "Msg",
            Packaged = 1,
            Items = new[] { row }
        });
        SetPrivateStoreSellNetMsg decoded = NetCodec.DecodeSetPrivateStoreSell(encoded);
        Assert.AreEqual("Msg", decoded.Message);
        Assert.AreEqual(1, decoded.Packaged);
        Assert.AreEqual(3, decoded.Items[0].InventoryObjectId);
    }

    [Test]
    public void PrivateStoreSell_action_is_registered()
    {
        string path = Path.Combine(Application.dataPath, "Scripts/Game/Action/PlayerActions.Core.cs");
        StringAssert.Contains("new PrivateStoreSellAction()", File.ReadAllText(path));
        StringAssert.DoesNotContain(
            "ActionType.PrivateStoreSell,\n            ActionType.Mount",
            File.ReadAllText(path));
    }

    [Test]
    public void Manage_sell_price_prompt_uses_systemmsg_322_in_source()
    {
        string path = Path.Combine(
            Application.dataPath,
            "Scripts/UI/Game/Merchant/DealerWindow.PrivateStore.cs");
        string source = File.ReadAllText(path);
        StringAssert.Contains("SystemMsgSellPricePrompt", source);
        StringAssert.Contains("MaybePromptManageStorePrice", source);
        StringAssert.Contains("RequestSetPrivateStoreSellCommand", File.ReadAllText(
            Path.Combine(Application.dataPath, "Scripts/UI/Game/Merchant/DealerWindow.Actions.Core.cs")));
    }

    [Test]
    public void Manage_sell_quantity_cap_matches_player_bag_sell()
    {
        var shot = new Product(0, 10, 250, (int)EnumType2.TYPE2_OTHER, 0, 0, 0, 0, 2509);
        int maxSell = ShopQuantityLimits.MaxForTransfer(
            L2Slot.SlotType.PriceSell,
            shot,
            ProductType.SELL,
            modifySell: true);
        int maxStore = ShopQuantityLimits.MaxForTransfer(
            L2Slot.SlotType.PriceSell,
            shot,
            ProductType.PrivateStoreManageSell,
            modifySell: true);
        Assert.AreEqual(maxSell, maxStore);
        Assert.AreEqual(250, maxStore);
    }
}