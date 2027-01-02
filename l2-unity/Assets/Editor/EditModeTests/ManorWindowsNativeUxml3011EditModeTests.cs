using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>#3011 Batch 12: SeedInfoWindow + SellCropListWindow native il-native-* USS/UXML (manor popups).</summary>
public sealed class ManorWindowsNativeUxml3011EditModeTests
{
    const string SeedInfoUxmlPath = "Assets/Resources/Data/UI/_Elements/Game/Manor/SeedInfoWindow.uxml";
    const string SellCropUxmlPath = "Assets/Resources/Data/UI/_Elements/Game/Manor/SellCropListWindow.uxml";
    const string StyleSheetAssetPath = "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss";
    const string SeedInfoChromePath = "Assets/Scripts/UI/Game/Manor/SeedInfoWindowChrome.cs";
    const string SeedInfoHelpersPath = "Assets/Scripts/UI/Game/Manor/SeedInfoWindow.Helpers.cs";
    const string SeedInfoCorePath = "Assets/Scripts/UI/Game/Manor/SeedInfoWindow.Core.cs";
    const string SellCropChromePath = "Assets/Scripts/UI/Game/Manor/SellCropListWindowChrome.cs";
    const string SellCropHelpersPath = "Assets/Scripts/UI/Game/Manor/SellCropListWindow.Helpers.cs";
    const string SellCropLifecyclePath = "Assets/Scripts/UI/Game/Manor/SellCropListWindow.Lifecycle.cs";
    const string SellCropUiPath = "Assets/Scripts/UI/Game/Manor/SellCropListWindow.Ui.Core.cs";

    static VisualElement LoadSeedInfoRoot()
    {
        var uxml = Resources.Load<VisualTreeAsset>(SeedInfoWindowCatalog.UxmlResource);
        Assert.IsNotNull(uxml, "SeedInfoWindow.uxml must load from Resources");
        VisualElement root = uxml.Instantiate().Q("SeedInfoWnd");
        Assert.IsNotNull(root, "SeedInfoWnd root");
        return root;
    }

    static VisualElement LoadSellCropRoot()
    {
        var uxml = Resources.Load<VisualTreeAsset>(SellCropListWindowCatalog.UxmlResource);
        Assert.IsNotNull(uxml, "SellCropListWindow.uxml must load from Resources");
        VisualElement root = uxml.Instantiate().Q("SellCropListWnd");
        Assert.IsNotNull(root, "SellCropListWnd root");
        return root;
    }

    [Test]
    public void Native_SeedInfo_uxml_has_no_inline_styles_or_window_template()
    {
        string text = File.ReadAllText(SeedInfoUxmlPath);
        Assert.IsFalse(text.Contains("style=\""), "SeedInfoWindow.uxml must not use inline style attributes");
        StringAssert.DoesNotContain("WindowTemplate", text);
        StringAssert.DoesNotContain("<ui:Instance", text);
        StringAssert.DoesNotContain("merchant-window", text);
        StringAssert.DoesNotContain("quantity-window", text);
    }

    [Test]
    public void Native_SellCrop_uxml_has_no_inline_styles_or_window_template()
    {
        string text = File.ReadAllText(SellCropUxmlPath);
        Assert.IsFalse(text.Contains("style=\""), "SellCropListWindow.uxml must not use inline style attributes");
        StringAssert.DoesNotContain("WindowTemplate", text);
        StringAssert.DoesNotContain("<ui:Instance", text);
    }

    [Test]
    public void Native_SeedInfo_root_uses_il_native_window_class_and_manor_tab_controls()
    {
        VisualElement root = LoadSeedInfoRoot();
        Assert.IsTrue(root.ClassListContains(SeedInfoWindowCatalog.NativeWindowClass));
        Assert.IsNotNull(root.Q("content"));
        Assert.IsTrue(root.Q("content").ClassListContains(SeedInfoWindowCatalog.ContentClass));
        Assert.IsNotNull(root.Q("seedContent"));
        Assert.IsNotNull(root.Q("footerContent"));
        Assert.IsNotNull(root.Q("InventoryTabView"));
        Assert.IsNotNull(root.Q("tab-header-container"));
        Assert.IsNotNull(root.Q("tab-content-container"));
        Assert.IsNotNull(root.Q("TabLine"));
    }

    [Test]
    public void Native_SellCrop_root_uses_il_native_window_class_and_table_footer_controls()
    {
        VisualElement root = LoadSellCropRoot();
        Assert.IsTrue(root.ClassListContains(SellCropListWindowCatalog.NativeWindowClass));
        Assert.IsNotNull(root.Q("content"));
        Assert.IsTrue(root.Q("content").ClassListContains(SellCropListWindowCatalog.ContentClass));
        Assert.IsNotNull(root.Q("seedContent"));
        Assert.IsNotNull(root.Q("buttons"));
        Assert.IsNotNull(root.Q<Button>("Change"));
        Assert.IsNotNull(root.Q<Button>("SuccessButton"));
        Assert.IsNotNull(root.Q<Button>("CloseButton"));
    }

    [Test]
    public void Native_Manor_uss_declares_window_size_and_tab_art()
    {
        string uss = File.ReadAllText(StyleSheetAssetPath);
        StringAssert.Contains(".il-native-seed-info-window,", uss);
        StringAssert.Contains(".il-native-sell-crop-list-window {", uss);
        string windowBlock = uss.Split(".il-native-seed-info-window,")[1].Split('}')[0];
        StringAssert.Contains("width: 650px", windowBlock);
        StringAssert.Contains("height: 400px", windowBlock);
        StringAssert.Contains(".il-native-seed-info-tab-header-line", uss);
        StringAssert.Contains("Tab_DF_Bg_line", uss);
        StringAssert.Contains(".il-native-seed-info-content .tab-header.active", uss);
        StringAssert.Contains("Tab_DF_Tab_Selected", uss);
        StringAssert.Contains(".il-native-sell-crop-list-action-btn", uss);
    }

    [Test]
    public void Native_SeedInfo_runtime_uses_title_chrome_not_legacy_frame_template()
    {
        string chrome = File.ReadAllText(SeedInfoChromePath);
        StringAssert.Contains("InterludeWindowTitleChrome.EnsureTitleBar", chrome);
        StringAssert.Contains("InterludeWindowTitleChrome.CloseButtonName", chrome);
        StringAssert.DoesNotContain("btn-close-frame", chrome);
        StringAssert.DoesNotContain("drag-area", chrome);

        string lifecycle = File.ReadAllText(SeedInfoCorePath);
        StringAssert.Contains("SeedInfoWindowCatalog.UxmlResource", lifecycle);

        string helpers = File.ReadAllText(SeedInfoHelpersPath);
        StringAssert.Contains("SeedInfoWindowChrome.Apply", helpers);
        StringAssert.Contains("OnCenterScreen", helpers);
        StringAssert.DoesNotContain("btn-close-frame", helpers);
        StringAssert.DoesNotContain("drag-area", helpers);
    }

    [Test]
    public void Native_SellCrop_runtime_uses_title_chrome_not_legacy_frame_template()
    {
        string chrome = File.ReadAllText(SellCropChromePath);
        StringAssert.Contains("InterludeWindowTitleChrome.EnsureTitleBar", chrome);
        StringAssert.Contains("InterludeWindowTitleChrome.CloseButtonName", chrome);
        StringAssert.DoesNotContain("btn-close-frame", chrome);
        StringAssert.DoesNotContain("drag-area", chrome);

        string lifecycle = File.ReadAllText(SellCropLifecyclePath);
        StringAssert.Contains("SellCropListWindowCatalog.UxmlResource", lifecycle);

        string helpers = File.ReadAllText(SellCropHelpersPath);
        StringAssert.Contains("SellCropListWindowChrome.Apply", helpers);

        string ui = File.ReadAllText(SellCropUiPath);
        StringAssert.Contains("OnCenterScreen", ui);
        StringAssert.DoesNotContain("btn-close-frame", ui);
        StringAssert.DoesNotContain("drag-area", ui);
    }
}