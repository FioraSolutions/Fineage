using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>#3011 Batch 3: SkillListWindow native il-native-* USS/UXML (MagicSkillWnd popup + MainWnd embed).</summary>
public sealed class SkillListWindowNativeUxml3011EditModeTests
{
    const string UxmlPath = "Assets/Resources/Data/UI/_Elements/Game/SkillLearn/SkillListWindow.uxml";
    const string StyleSheetAssetPath = "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss";
    const string HelpersPath = "Assets/Scripts/UI/Game/SkillLearn/SkillListWindow.Helpers.cs";
    const string ListCorePath = "Assets/Scripts/UI/Game/SkillLearn/SkillListWindow.List.Core.cs";

    static VisualElement LoadMagicSkillRoot()
    {
        var uxml = Resources.Load<VisualTreeAsset>(SkillListWindowCatalog.UxmlResource);
        Assert.IsNotNull(uxml, "SkillListWindow.uxml must load from Resources");
        VisualElement root = uxml.Instantiate().Q("MagicSkillWnd");
        Assert.IsNotNull(root, "MagicSkillWnd root");
        return root;
    }

    [Test]
    public void Native_SkillList_uxml_has_no_inline_styles_or_window_template()
    {
        string text = File.ReadAllText(UxmlPath);
        Assert.IsFalse(text.Contains("style=\""), "SkillListWindow.uxml must not use inline style attributes");
        StringAssert.DoesNotContain("WindowTemplate", text);
        StringAssert.DoesNotContain("<ui:Instance", text);
        StringAssert.DoesNotContain("inventory-window", text);
        StringAssert.DoesNotContain("skills-list-window", text);
        StringAssert.DoesNotContain("skills-panel", text);
    }

    [Test]
    public void Native_SkillList_root_uses_il_native_window_class_and_tab_hosts()
    {
        VisualElement root = LoadMagicSkillRoot();
        Assert.IsTrue(root.ClassListContains(SkillListWindowCatalog.NativeWindowClass));
        Assert.IsNotNull(root.Q("content"));
        Assert.IsNotNull(root.Q("InventoryTabView"));
        Assert.IsNotNull(root.Q("tab-header-container"));
        Assert.IsNotNull(root.Q("tab-content-container"));
        Assert.IsNotNull(root.Q("CloseButton"));
        Assert.IsTrue(root.Q("content").ClassListContains(SkillListWindowCatalog.ContentClass));
    }

    [Test]
    public void Native_SkillList_uss_declares_window_size_and_interior_art_via_resource()
    {
        string uss = File.ReadAllText(StyleSheetAssetPath);
        StringAssert.Contains(".il-native-skill-list-window {", uss);
        string windowBlock = uss.Split(".il-native-skill-list-window {")[1].Split('}')[0];
        StringAssert.Contains("width: 256px", windowBlock);
        StringAssert.Contains("height: 401px", windowBlock);
        StringAssert.Contains("Frame_DF_Large_Bg_Darker_Center_Alpha", uss);
        StringAssert.Contains(".il-native-skill-list-content.il-native-skill-list-embed", uss);
        StringAssert.Contains("#SkillsHost > .il-native-skill-list-content", uss);
        StringAssert.DoesNotContain(".skills-list-window", uss);
        StringAssert.DoesNotContain(".skills-panel {", uss);
    }

    [Test]
    public void Native_SkillList_runtime_uses_title_chrome_not_legacy_frame_template()
    {
        string helpers = File.ReadAllText(HelpersPath);
        StringAssert.Contains("InterludeWindowTitleChrome.EnsureTitleBar", helpers);
        StringAssert.Contains("InterludeWindowTitleChrome.CloseButtonName", helpers);
        StringAssert.Contains("SkillListWindowCatalog.UxmlResource", helpers);
        StringAssert.Contains("il-native-skill-list-embed", helpers);
        StringAssert.DoesNotContain("btn-close-frame", helpers);
        StringAssert.DoesNotContain("drag-area", helpers);
        StringAssert.DoesNotContain("body.style.left", helpers);
        StringAssert.DoesNotContain("body.style.paddingTop", helpers);

        string listCore = File.ReadAllText(ListCorePath);
        StringAssert.Contains("OnCenterScreen", listCore);
        StringAssert.DoesNotContain("btn-close-frame", listCore);
        StringAssert.DoesNotContain("drag-area", listCore);
    }
}