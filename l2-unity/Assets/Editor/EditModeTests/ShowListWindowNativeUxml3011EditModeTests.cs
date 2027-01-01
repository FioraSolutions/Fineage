using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>#3011 Batch 6: ShowListWindow native il-native-* USS/UXML (SelectDeliver / package recipient popup).</summary>
public sealed class ShowListWindowNativeUxml3011EditModeTests
{
    const string UxmlPath = "Assets/Resources/Data/UI/_Elements/Game/ShowList/ShowListWindow.uxml";
    const string StyleSheetAssetPath = "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss";
    const string ChromePath = "Assets/Scripts/UI/Game/ShowListWindowChrome.cs";
    const string LifecycleHelpersPath = "Assets/Scripts/UI/Game/ShowListWindow.Lifecycle.Helpers.cs";
    const string CorePath = "Assets/Scripts/UI/Game/ShowListWindow.Core.cs";
    const string ManagePath = "Assets/Scripts/UI/Game/Craft/RecipeShopManageWindow.cs";

    static VisualElement LoadShowListRoot()
    {
        var uxml = Resources.Load<VisualTreeAsset>(ShowListWindowCatalog.UxmlResource);
        Assert.IsNotNull(uxml, "ShowListWindow.uxml must load from Resources");
        VisualElement root = uxml.Instantiate().Q("ShowListWnd");
        Assert.IsNotNull(root, "ShowListWnd root");
        return root;
    }

    [Test]
    public void Native_ShowList_uxml_has_no_inline_styles_or_window_template()
    {
        string text = File.ReadAllText(UxmlPath);
        Assert.IsFalse(text.Contains("style=\""), "ShowListWindow.uxml must not use inline style attributes");
        StringAssert.DoesNotContain("WindowTemplate", text);
        StringAssert.DoesNotContain("<ui:Instance", text);
        StringAssert.DoesNotContain("l2-drop-down-windows", text);
    }

    [Test]
    public void Native_ShowList_root_uses_il_native_window_class_and_package_controls()
    {
        VisualElement root = LoadShowListRoot();
        Assert.IsTrue(root.ClassListContains(ShowListWindowCatalog.NativeWindowClass));
        Assert.IsNotNull(root.Q("content"));
        Assert.IsTrue(root.Q("content").ClassListContains(ShowListWindowCatalog.ContentClass));
        Assert.IsNotNull(root.Q<DropdownField>("comboBox"));
        Assert.IsNotNull(root.Q<Label>("textLabel"));
        Assert.IsNotNull(root.Q<Button>("StartButton"));
        Assert.IsNotNull(root.Q<Button>("CancelButton"));
        Assert.IsNotNull(root.Q("animelement"));
    }

    [Test]
    public void Native_ShowList_uss_declares_window_size_and_panel_backgrounds()
    {
        string uss = File.ReadAllText(StyleSheetAssetPath);
        StringAssert.Contains(".il-native-show-list-window {", uss);
        string windowBlock = uss.Split(".il-native-show-list-window {")[1].Split('}')[0];
        StringAssert.Contains("width: 277px", windowBlock);
        StringAssert.Contains("height: 265px", windowBlock);
        StringAssert.Contains(".il-native-show-list-back-main", uss);
        StringAssert.Contains(".il-native-show-list-prompt", uss);
    }

    [Test]
    public void Native_ShowList_runtime_uses_title_chrome_not_legacy_frame_template()
    {
        string chrome = File.ReadAllText(ChromePath);
        StringAssert.Contains("InterludeWindowTitleChrome.EnsureTitleBar", chrome);
        StringAssert.Contains("InterludeWindowTitleChrome.CloseButtonName", chrome);
        StringAssert.DoesNotContain("btn-close-frame", chrome);
        StringAssert.DoesNotContain("drag-area", chrome);

        string lifecycle = File.ReadAllText(LifecycleHelpersPath);
        StringAssert.Contains("ShowListWindowCatalog.UxmlResource", lifecycle);
        StringAssert.Contains("ShowListWindowChrome.Apply", lifecycle);

        string core = File.ReadAllText(CorePath);
        StringAssert.Contains("OnCenterScreen", core);
        StringAssert.DoesNotContain("btn-close-frame", core);
        StringAssert.DoesNotContain("drag-area", core);

        string manage = File.ReadAllText(ManagePath);
        StringAssert.Contains("ShowListWindowCatalog.UxmlResource", manage);
        StringAssert.Contains("ShowListWindowChrome.Apply", manage);
        StringAssert.DoesNotContain("btn-close-frame", manage);
    }
}