using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>#3011 Batch 4: RecipeBookWindow native il-native-* USS/UXML (RecipeBookWnd popup).</summary>
public sealed class RecipeBookWindowNativeUxml3011EditModeTests
{
    const string UxmlPath = "Assets/Resources/Data/UI/_Elements/Game/Craft/RecipeBookWindow.uxml";
    const string StyleSheetAssetPath = "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss";
    const string HelpersPath = "Assets/Scripts/UI/Game/Craft/RecipeBookWindow.Helpers.cs";
    const string ChromePath = "Assets/Scripts/UI/Game/Craft/RecipeBookWindowChrome.cs";
    const string LifecyclePath = "Assets/Scripts/UI/Game/Craft/RecipeBookWindow.cs";
    const string BrowsePath = "Assets/Scripts/UI/Game/Craft/RecipeShopBrowseWindow.cs";

    static VisualElement LoadRecipeBookRoot()
    {
        var uxml = Resources.Load<VisualTreeAsset>(RecipeBookWindowCatalog.UxmlResource);
        Assert.IsNotNull(uxml, "RecipeBookWindow.uxml must load from Resources");
        VisualElement root = uxml.Instantiate().Q("RecipeBookWnd");
        Assert.IsNotNull(root, "RecipeBookWnd root");
        return root;
    }

    [Test]
    public void Native_RecipeBook_uxml_has_no_inline_styles_or_window_template()
    {
        string text = File.ReadAllText(UxmlPath);
        Assert.IsFalse(text.Contains("style=\""), "RecipeBookWindow.uxml must not use inline style attributes");
        StringAssert.DoesNotContain("WindowTemplate", text);
        StringAssert.DoesNotContain("<ui:Instance", text);
        StringAssert.DoesNotContain("merchant-window", text);
        StringAssert.DoesNotContain("quantity-window", text);
    }

    [Test]
    public void Native_RecipeBook_root_uses_il_native_window_class_and_tab_hosts()
    {
        VisualElement root = LoadRecipeBookRoot();
        Assert.IsTrue(root.ClassListContains(RecipeBookWindowCatalog.NativeWindowClass));
        Assert.IsNotNull(root.Q("Content"));
        Assert.IsNotNull(root.Q("InventoryTabView"));
        Assert.IsNotNull(root.Q("tab-header-container"));
        Assert.IsNotNull(root.Q("tab-content-container"));
        Assert.IsNotNull(root.Q<Label>("titleLabel"));
        Assert.IsNotNull(root.Q<Label>("sizeLabel"));
        Assert.IsNotNull(root.Q<Button>("TrashBtn"));
        Assert.IsTrue(root.Q("Content").ClassListContains(RecipeBookWindowCatalog.ContentClass));
    }

    [Test]
    public void Native_RecipeBook_uss_declares_window_size_and_interior_art_via_resource()
    {
        string uss = File.ReadAllText(StyleSheetAssetPath);
        StringAssert.Contains(".il-native-recipe-book-window {", uss);
        string windowBlock = uss.Split(".il-native-recipe-book-window {")[1].Split('}')[0];
        StringAssert.Contains("width: 275px", windowBlock);
        StringAssert.Contains("height: 410px", windowBlock);
        StringAssert.Contains("Frame_DF_Large_Bg_Darker_Center_Alpha", uss);
        StringAssert.Contains(".il-native-recipe-book-trash-btn", uss);
        StringAssert.Contains("inventory_trash", uss);
    }

    [Test]
    public void Native_RecipeBook_runtime_uses_title_chrome_not_legacy_frame_template()
    {
        string chrome = File.ReadAllText(ChromePath);
        StringAssert.Contains("InterludeWindowTitleChrome.EnsureTitleBar", chrome);
        StringAssert.Contains("InterludeWindowTitleChrome.CloseButtonName", chrome);
        StringAssert.DoesNotContain("btn-close-frame", chrome);
        StringAssert.DoesNotContain("drag-area", chrome);

        string lifecycle = File.ReadAllText(LifecyclePath);
        StringAssert.Contains("RecipeBookWindowCatalog.UxmlResource", lifecycle);
        StringAssert.Contains("OnCenterScreen", lifecycle);
        StringAssert.DoesNotContain("btn-close-frame", lifecycle);
        StringAssert.DoesNotContain("drag-area", lifecycle);

        string helpers = File.ReadAllText(HelpersPath);
        StringAssert.Contains("RecipeBookWindowChrome.Apply", helpers);

        string browse = File.ReadAllText(BrowsePath);
        StringAssert.Contains("RecipeBookWindowChrome.Apply", browse);
        StringAssert.DoesNotContain("btn-close-frame", browse);
        StringAssert.DoesNotContain("drag-area", browse);
    }
}