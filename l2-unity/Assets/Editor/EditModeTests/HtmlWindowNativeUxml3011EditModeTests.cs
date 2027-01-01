using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>#3011 Batch 11: HtmlWindow native il-native-* USS/UXML (NPC HTML + community board).</summary>
public sealed class HtmlWindowNativeUxml3011EditModeTests
{
    const string UxmlPath = "Assets/Resources/Data/UI/_Elements/Game/HtmlWindow.uxml";
    const string StyleSheetAssetPath = "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss";
    const string ChromePath = "Assets/Scripts/UI/Game/HtmlWindowChrome.cs";
    const string HelpersPath = "Assets/Scripts/UI/Game/HtmlWindow.Helpers.cs";

    static VisualElement LoadHtmlRoot()
    {
        var uxml = Resources.Load<VisualTreeAsset>(HtmlWindowCatalog.UxmlResource);
        Assert.IsNotNull(uxml, "HtmlWindow.uxml must load from Resources");
        VisualElement root = uxml.Instantiate().Q("HtmlWnd");
        Assert.IsNotNull(root, "HtmlWnd root");
        return root;
    }

    [Test]
    public void Native_Html_uxml_has_no_inline_styles_or_window_template()
    {
        string text = File.ReadAllText(UxmlPath);
        Assert.IsFalse(text.Contains("style=\""), "HtmlWindow.uxml must not use inline style attributes");
        StringAssert.DoesNotContain("WindowTemplate", text);
        StringAssert.DoesNotContain("<ui:Instance", text);
    }

    [Test]
    public void Native_Html_root_uses_il_native_window_class_and_html_controls()
    {
        VisualElement root = LoadHtmlRoot();
        Assert.IsTrue(root.ClassListContains(HtmlWindowCatalog.NativeWindowClass));
        Assert.IsNotNull(root.Q("CommunityTopButtons"));
        Assert.IsNotNull(root.Q<Button>("CommunityBtnHome"));
        Assert.IsNotNull(root.Q<Button>("CommunityBtnMail"));
        Assert.IsNotNull(root.Q<ScrollView>("HtmlScrollView"));
        VisualElement content = root.Q("Content");
        Assert.IsNotNull(content);
        Assert.IsTrue(content.ClassListContains("content"));
        Assert.IsTrue(content.ClassListContains(HtmlWindowCatalog.ContentClass));
    }

    [Test]
    public void Native_Html_uss_declares_normal_window_size_and_scroll_layout()
    {
        string uss = File.ReadAllText(StyleSheetAssetPath);
        StringAssert.Contains(".il-native-html-window {", uss);
        string windowBlock = uss.Split(".il-native-html-window {")[1].Split('}')[0];
        StringAssert.Contains("width: 340px", windowBlock);
        StringAssert.Contains("height: 400px", windowBlock);
        StringAssert.Contains(".il-native-html-community-tabs", uss);
        StringAssert.Contains(".il-native-html-scroll-content", uss);
    }

    [Test]
    public void Native_Html_runtime_uses_title_chrome_not_legacy_frame_template()
    {
        string chrome = File.ReadAllText(ChromePath);
        StringAssert.Contains("InterludeWindowTitleChrome.EnsureTitleBar", chrome);
        StringAssert.Contains("InterludeWindowTitleChrome.CloseButtonName", chrome);
        StringAssert.DoesNotContain("btn-close-frame", chrome);
        StringAssert.DoesNotContain("drag-area", chrome);

        string helpers = File.ReadAllText(HelpersPath);
        StringAssert.Contains("HtmlWindowCatalog.UxmlResource", helpers);
        StringAssert.Contains("HtmlWindowChrome.Apply", helpers);
        StringAssert.DoesNotContain("btn-close-frame", helpers);
        StringAssert.DoesNotContain("drag-area", helpers);
    }
}