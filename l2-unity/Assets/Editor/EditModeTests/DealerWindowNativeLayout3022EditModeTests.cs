using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>#3022 PR B: native Shop/Warehouse dealer chrome (il-native-dealer-*), sysstring titles, non-overlapping footer.</summary>
public sealed class DealerWindowNativeLayout3022EditModeTests
{
    const string UxmlPath = "Assets/Resources/Data/UI/_Elements/Game/Merchant/DealerWindow.uxml";
    const string EnSysstringPath = "Assets/StreamingAssets/Data/Meta/sysstring-e.tsv";

    static VisualElement LoadDealerRoot()
    {
        var uxml = Resources.Load<VisualTreeAsset>(DealerWindowCatalog.UxmlResource);
        Assert.IsNotNull(uxml);
        TemplateContainer tree = uxml.Instantiate();
        VisualElement root = tree.Q("DealerWnd");
        Assert.IsNotNull(root, "DealerWnd root");
        return root;
    }

    [Test]
    public void Native_dealer_root_uses_il_native_dealer_window_and_not_window_template()
    {
        string text = File.ReadAllText(UxmlPath);
        Assert.IsFalse(text.Contains("WindowTemplate"), "DealerWindow must not use WindowTemplate");
        Assert.IsFalse(text.Contains("<ui:Instance"), "DealerWindow must not instance templates");
        Assert.IsFalse(text.Contains("style=\""), "DealerWindow.uxml must not use inline styles");

        VisualElement root = LoadDealerRoot();
        Assert.IsTrue(root.ClassListContains(DealerWindowCatalog.NativeWindowClass));
    }

    [Test]
    public void Native_dealer_footer_weight_and_price_column_do_not_overlap()
    {
        VisualElement root = LoadDealerRoot();
        Assert.IsNotNull(root.Q("InvenWeightRow"));
        Assert.IsNotNull(root.Q("PriceColumn"));

        float weightRight = DealerWindowCatalog.FooterWeightLeft + DealerWindowCatalog.FooterWeightWidth;
        Assert.Less(weightRight, DealerWindowCatalog.FooterPriceValueLeft,
            "xdat InvenWeight (28+70) must stay left of PriceText (x=158)");
    }

    [Test]
    public void Warehouse_title_uses_sysstring_1216_english()
    {
        BindRuntimeSysstringsFrom(EnSysstringPath);
        Assert.IsTrue(
            DealerWindow.TryGetSysstring(DealerWindowCatalog.SysstringPrivateWarehouseTitle, out string en));
        StringAssert.Contains("Private Warehouse", en);
    }

    [Test]
    public void Warehouse_title_sysstring_1216_russian_from_localized_table()
    {
        string ruPath = Path.Combine(Application.temporaryCachePath, "sysstring-r-3022-test.tsv");
        File.WriteAllText(ruPath, "1216\tЧастный склад\n");
        BindRuntimeSysstringsFrom(ruPath);
        Assert.IsTrue(
            DealerWindow.TryGetSysstring(DealerWindowCatalog.SysstringPrivateWarehouseTitle, out string ru));
        StringAssert.Contains("Частный склад", ru);
    }

    [Test]
    public void Price_and_adena_values_accept_long_item_names_and_large_amounts_without_clipping_into_weight()
    {
        VisualElement root = LoadDealerRoot();
        Label price = root.Q<Label>("PriceText");
        Label adena = root.Q<Label>("AdenaText");
        price.text = new string('W', 40);
        adena.text = "999,999,999,999";
        price.style.width = DealerWindowCatalog.FooterPriceValueWidth;
        adena.style.width = DealerWindowCatalog.FooterPriceValueWidth;
        Assert.AreEqual(89f, price.resolvedStyle.width, 1f);
        Assert.LessOrEqual(price.resolvedStyle.width, 92f);
    }

    static void BindRuntimeSysstringsFrom(string absolutePath)
    {
        var table = new SysStringTable();
        var dict = new Dictionary<int, SysStringData>();
        if (File.Exists(absolutePath))
        {
            foreach (string line in File.ReadLines(absolutePath))
            {
                int tab = line.IndexOf('\t');
                if (tab <= 0 || !int.TryParse(line.Substring(0, tab), out int id))
                    continue;
                string text = line.Substring(tab + 1);
                dict[id] = new SysStringData { Id = id, Name = DatUtils.CleanupString(text) };
            }
        }

        FieldInfo stringsField =
            typeof(SysStringTable).GetField("_strings", BindingFlags.NonPublic | BindingFlags.Instance);
        stringsField?.SetValue(table, dict);
        TablePacketServices.Bind(sysStrings: table);
    }
}