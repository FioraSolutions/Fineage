using System.IO;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;

/// <summary>Private-store message dialog, package checkbox, and manage footer (Refs FioraSolutions/Fineage-Backend#296).</summary>
public sealed class PrivateStoreManageChromeEditModeTests
{
    [Test]
    public void Dealer_catalog_matches_PrivateShopWnd_xdat_footer()
    {
        string json = File.ReadAllText(
            Path.Combine(Application.dataPath, "../docs/ui-original/PrivateShopWnd.json"));
        StringAssert.Contains("\"name\": \"CheckBulk\"", json);
        StringAssert.Contains("\"titleIndex\": 1198", json);
        StringAssert.Contains("\"name\": \"MessageButton\"", json);
        Assert.AreEqual(11f, DealerWindowCatalog.PrivateShopCheckBulkLeft);
        Assert.AreEqual(350f, DealerWindowCatalog.PrivateShopCheckBulkTop);
        Assert.AreEqual(10f, DealerWindowCatalog.PrivateShopStopButtonLeft);
        Assert.AreEqual(87f, DealerWindowCatalog.PrivateShopMessageButtonLeft);
        Assert.AreEqual(164f, DealerWindowCatalog.PrivateShopOkButtonLeft);
    }

    [Test]
    public void Dialog_style2_uses_EditShopMessage_id()
    {
        Assert.AreEqual(555, DialogBoxIds.EditShopMessage);
        string path = Path.Combine(Application.dataPath, "Scripts/UI/Game/Dialog/DialogBoxWindow.TextInput.cs");
        StringAssert.Contains("ShowTextEdit", File.ReadAllText(path));
        StringAssert.Contains("DialogBoxStyle.Text", File.ReadAllText(path));
    }

    [Test]
    public void Manage_sell_commit_reads_packaged_from_DealerWindow_source()
    {
        string dealer = Path.Combine(Application.dataPath, "Scripts/UI/Game/Merchant/DealerWindow.Actions.Core.cs");
        StringAssert.Contains("_privateStorePackaged", File.ReadAllText(dealer));
        string manage = Path.Combine(
            Application.dataPath,
            "Scripts/UI/Game/Merchant/DealerWindow.PrivateStore.Manage.cs");
        string src = File.ReadAllText(manage);
        StringAssert.Contains("SetPrivateStorePackaged", src);
        StringAssert.Contains("CheckBulk", src);
        StringAssert.Contains("PromptPrivateStoreMessage", src);
    }

    [Test]
    public void Browse_sell_list_passes_packaged_and_store_name()
    {
        string ui = Path.Combine(Application.dataPath, "Scripts/Networking/Net/Domain/NetPrivateStoreUi.cs");
        StringAssert.Contains("list.Packaged", File.ReadAllText(ui));
        StringAssert.Contains("list.StoreName", File.ReadAllText(ui));
    }

    [Test]
    public void SetPrivateStoreSell_codec_still_carries_message_and_packaged()
    {
        var encoded = NetCodec.EncodeSetPrivateStoreSell(new SetPrivateStoreSellNetMsg
        {
            Message = "Hello",
            Packaged = 1,
            Items = new[] { new PrivateStoreSellRowNet { InventoryObjectId = 1, ItemId = 57, Count = 1, Price = 3 } }
        });
        var back = NetCodec.DecodeSetPrivateStoreSell(encoded);
        Assert.AreEqual("Hello", back.Message);
        Assert.AreEqual(1, back.Packaged);
    }
}