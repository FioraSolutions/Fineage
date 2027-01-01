using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>#3011 Batch 10: MultiSellWindow native il-native-* USS/UXML (multi-sell exchange shop popup).</summary>
public sealed class MultiSellWindowNativeUxml3011EditModeTests
{
    const string UxmlPath = "Assets/Resources/Data/UI/_Elements/Game/Merchant/MultiSellWindow.uxml";
    const string StyleSheetAssetPath = "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss";
    const string ChromePath = "Assets/Scripts/UI/Game/Merchant/MultiSellWindowChrome.cs";
    const string HelpersPath = "Assets/Scripts/UI/Game/Merchant/MultiSellWindow.Helpers.cs";
    const string LifecycleHelpersPath = "Assets/Scripts/UI/Game/Merchant/MultiSellWindow.Lifecycle.Helpers.cs";

    static VisualElement LoadMultiSellRoot()
    {
        var uxml = Resources.Load<VisualTreeAsset>(MultiSellWindowCatalog.UxmlResource);
        Assert.IsNotNull(uxml, "MultiSellWindow.uxml must load from Resources");
        VisualElement root = uxml.Instantiate().Q("MultiSellWnd");
        Assert.IsNotNull(root, "MultiSellWnd root");
        return root;
    }

    [Test]
    public void Native_MultiSell_uxml_has_no_inline_styles_or_window_template()
    {
        string text = File.ReadAllText(UxmlPath);
        Assert.IsFalse(text.Contains("style=\""), "MultiSellWindow.uxml must not use inline style attributes");
        StringAssert.DoesNotContain("WindowTemplate", text);
        StringAssert.DoesNotContain("<ui:Instance", text);
        StringAssert.DoesNotContain("merchant-window", text);
        StringAssert.DoesNotContain("quantity-window", text);
    }

    [Test]
    public void Native_MultiSell_root_uses_il_native_window_class_and_exchange_controls()
    {
        VisualElement root = LoadMultiSellRoot();
        Assert.IsTrue(root.ClassListContains(MultiSellWindowCatalog.NativeWindowClass));
        Assert.IsNotNull(root.Q("Content"));
        Assert.IsTrue(root.Q("Content").ClassListContains(MultiSellWindowCatalog.ContentClass));
        Assert.IsNotNull(root.Q("InventoryTabView"));
        Assert.IsNotNull(root.Q("tab-header-container"));
        Assert.IsNotNull(root.Q("tab-content-container"));
        Assert.IsNotNull(root.Q<ScrollView>("1Panel-ScrollView"));
        Assert.IsNotNull(root.Q<ScrollView>("2Panel-ScrollView"));
        Assert.IsNotNull(root.Q<TextField>("UserInputField"));
        Assert.IsNotNull(root.Q<Button>("DeleteButton"));
        Assert.IsNotNull(root.Q<Button>("ExchangeButton"));
        Assert.IsNotNull(root.Q<Button>("CloseButton"));
        Assert.IsNotNull(root.Q<Label>("labelItem"));
        Assert.IsNotNull(root.Q<Label>("labelNecessary"));
    }

    [Test]
    public void Native_MultiSell_uss_declares_window_size_and_tab_trade_art_via_resource()
    {
        string uss = File.ReadAllText(StyleSheetAssetPath);
        StringAssert.Contains(".il-native-multisell-window {", uss);
        string windowBlock = uss.Split(".il-native-multisell-window {")[1].Split('}')[0];
        StringAssert.Contains("width: 528px", windowBlock);
        StringAssert.Contains("height: 448px", windowBlock);
        StringAssert.Contains(".il-native-multisell-tab-header-line", uss);
        StringAssert.Contains("Tab_DF_Bg_line", uss);
        StringAssert.Contains(".il-native-multisell-content .tab-header.active", uss);
        StringAssert.Contains("Tab_DF_Tab_Selected", uss);
    }

    [Test]
    public void Native_MultiSell_runtime_uses_title_chrome_not_legacy_frame_template()
    {
        string chrome = File.ReadAllText(ChromePath);
        StringAssert.Contains("InterludeWindowTitleChrome.EnsureTitleBar", chrome);
        StringAssert.Contains("InterludeWindowTitleChrome.CloseButtonName", chrome);
        StringAssert.DoesNotContain("btn-close-frame", chrome);
        StringAssert.DoesNotContain("drag-area", chrome);

        string lifecycle = File.ReadAllText(LifecycleHelpersPath);
        StringAssert.Contains("MultiSellWindowCatalog.UxmlResource", lifecycle);
        StringAssert.Contains("OnCenterScreen", lifecycle);
        StringAssert.DoesNotContain("btn-close-frame", lifecycle);
        StringAssert.DoesNotContain("drag-area", lifecycle);

        string helpers = File.ReadAllText(HelpersPath);
        StringAssert.Contains("MultiSellWindowChrome.Apply", helpers);
    }
}