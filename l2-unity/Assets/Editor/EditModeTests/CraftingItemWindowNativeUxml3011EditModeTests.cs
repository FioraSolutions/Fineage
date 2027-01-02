using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>#3011 Batch 7: CraftingItemWindow native il-native-* USS/UXML (recipe craft / Create item popup).</summary>
public sealed class CraftingItemWindowNativeUxml3011EditModeTests
{
    const string UxmlPath = "Assets/Resources/Data/UI/_Elements/Game/Craft/CraftingItemWindow.uxml";
    const string StyleSheetAssetPath = "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss";
    const string ChromePath = "Assets/Scripts/UI/Game/Craft/CraftingItemWindowChrome.cs";
    const string HelpersPath = "Assets/Scripts/UI/Game/Craft/CraftingItemWindow.Helpers.cs";
    const string LifecyclePath = "Assets/Scripts/UI/Game/Craft/CraftingItemWindow.cs";

    static VisualElement LoadCraftingItemRoot()
    {
        var uxml = Resources.Load<VisualTreeAsset>(CraftingItemWindowCatalog.UxmlResource);
        Assert.IsNotNull(uxml, "CraftingItemWindow.uxml must load from Resources");
        VisualElement root = uxml.Instantiate().Q("CraftingItemWnd");
        Assert.IsNotNull(root, "CraftingItemWnd root");
        return root;
    }

    [Test]
    public void Native_CraftingItem_uxml_has_no_inline_styles_or_window_template()
    {
        string text = File.ReadAllText(UxmlPath);
        Assert.IsFalse(text.Contains("style=\""), "CraftingItemWindow.uxml must not use inline style attributes");
        StringAssert.DoesNotContain("WindowTemplate", text);
        StringAssert.DoesNotContain("<ui:Instance", text);
        StringAssert.DoesNotContain("merchant-window", text);
        StringAssert.DoesNotContain("quantity-window", text);
    }

    [Test]
    public void Native_CraftingItem_root_uses_il_native_window_class_and_craft_controls()
    {
        VisualElement root = LoadCraftingItemRoot();
        Assert.IsTrue(root.ClassListContains(CraftingItemWindowCatalog.NativeWindowClass));
        Assert.IsNotNull(root.Q("Content"));
        Assert.IsTrue(root.Q("Content").ClassListContains(CraftingItemWindowCatalog.ContentClass));
        Assert.IsNotNull(root.Q("BodyBox"));
        Assert.IsNotNull(root.Q("ProgressGauge"));
        Assert.IsNotNull(root.Q("ProgressBg"));
        Assert.IsNotNull(root.Q<Label>("labelName"));
        Assert.IsNotNull(root.Q<Label>("labellQuantityData"));
        Assert.IsNotNull(root.Q<Button>("CreateButton"));
        Assert.IsNotNull(root.Q<Button>("BackButton"));
        Assert.IsNotNull(root.Q<Button>("CloseButton"));
        Assert.IsNotNull(root.Q<Button>("Change"));
    }

    [Test]
    public void Native_CraftingItem_uss_declares_window_size_and_mp_gauge_backgrounds()
    {
        string uss = File.ReadAllText(StyleSheetAssetPath);
        StringAssert.Contains(".il-native-crafting-item-window {", uss);
        string windowBlock = uss.Split(".il-native-crafting-item-window {")[1].Split('}')[0];
        StringAssert.Contains("width: 275px", windowBlock);
        StringAssert.Contains("height: 410px", windowBlock);
        StringAssert.Contains("Frame_DF_Large_Bg_Darker_Center_Alpha", uss);
        StringAssert.Contains(".il-native-crafting-item-gauge-cap-fill-left", uss);
        StringAssert.Contains("Gauge_DF_Attribute_Earth_Left", uss);
    }

    [Test]
    public void Native_CraftingItem_runtime_uses_title_chrome_not_legacy_frame_template()
    {
        string chrome = File.ReadAllText(ChromePath);
        StringAssert.Contains("InterludeWindowTitleChrome.EnsureTitleBar", chrome);
        StringAssert.Contains("InterludeWindowTitleChrome.CloseButtonName", chrome);
        StringAssert.DoesNotContain("btn-close-frame", chrome);
        StringAssert.DoesNotContain("drag-area", chrome);

        string lifecycle = File.ReadAllText(LifecyclePath);
        StringAssert.Contains("CraftingItemWindowCatalog.UxmlResource", lifecycle);
        StringAssert.Contains("OnCenterScreen", lifecycle);
        StringAssert.DoesNotContain("btn-close-frame", lifecycle);
        StringAssert.DoesNotContain("drag-area", lifecycle);

        string helpers = File.ReadAllText(HelpersPath);
        StringAssert.Contains("CraftingItemWindowChrome.Apply", helpers);
    }
}