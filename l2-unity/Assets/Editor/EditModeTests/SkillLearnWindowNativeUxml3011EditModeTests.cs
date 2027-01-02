using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>#3011 Batch 9: SkillLearnWindow native il-native-* USS/UXML (acquire-skill list popup).</summary>
public sealed class SkillLearnWindowNativeUxml3011EditModeTests
{
    const string UxmlPath = "Assets/Resources/Data/UI/_Elements/Game/SkillLearn/Learn/SkillLearnWindow.uxml";
    const string StyleSheetAssetPath = "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss";
    const string ChromePath = "Assets/Scripts/UI/Game/SkillLearn/Learn/SkillLearnWindowChrome.cs";
    const string CorePath = "Assets/Scripts/UI/Game/SkillLearn/Learn/SkillLearnWindow.Core.cs";
    const string HelpersPath = "Assets/Scripts/UI/Game/SkillLearn/Learn/SkillLearnWindow.Helpers.cs";

    static VisualElement LoadSkillLearnRoot()
    {
        var uxml = Resources.Load<VisualTreeAsset>(SkillLearnWindowCatalog.UxmlResource);
        Assert.IsNotNull(uxml, "SkillLearnWindow.uxml must load from Resources");
        VisualElement root = uxml.Instantiate().Q("SkillLearnWnd");
        Assert.IsNotNull(root, "SkillLearnWnd root");
        return root;
    }

    [Test]
    public void Native_SkillLearn_uxml_has_no_inline_styles_or_window_template()
    {
        string text = File.ReadAllText(UxmlPath);
        Assert.IsFalse(text.Contains("style=\""), "SkillLearnWindow.uxml must not use inline style attributes");
        StringAssert.DoesNotContain("WindowTemplate", text);
        StringAssert.DoesNotContain("<ui:Instance", text);
        StringAssert.DoesNotContain("DefaultSkillLearn", text);
    }

    [Test]
    public void Native_SkillLearn_root_uses_il_native_window_class_and_skill_list_hosts()
    {
        VisualElement root = LoadSkillLearnRoot();
        Assert.IsTrue(root.ClassListContains(SkillLearnWindowCatalog.NativeWindowClass));
        Assert.IsNotNull(root.Q("content"));
        Assert.IsTrue(root.Q("content").ClassListContains(SkillLearnWindowCatalog.ContentClass));
        Assert.IsNotNull(root.Q<ScrollView>("ScrollView"));
        Assert.IsNotNull(root.Q("Content"));
        Assert.IsNotNull(root.Q<Label>("spCount"));
        Assert.IsNotNull(root.Q("animelement"));
    }

    [Test]
    public void Native_SkillLearn_uss_declares_window_size_and_panel_backgrounds()
    {
        string uss = File.ReadAllText(StyleSheetAssetPath);
        StringAssert.Contains(".il-native-skill-learn-window,", uss);
        string windowBlock = uss.Split(".il-native-skill-learn-window,")[1].Split('}')[0];
        StringAssert.Contains("width: 290px", windowBlock);
        StringAssert.Contains("height: 400px", windowBlock);
        StringAssert.Contains(".il-native-skill-learn-back-main", uss);
        StringAssert.Contains(".il-native-skill-learn-sp-box", uss);
    }

    [Test]
    public void Native_SkillLearn_runtime_uses_title_chrome_not_legacy_frame_template()
    {
        string chrome = File.ReadAllText(ChromePath);
        StringAssert.Contains("InterludeWindowTitleChrome.EnsureTitleBar", chrome);
        StringAssert.Contains("InterludeWindowTitleChrome.CloseButtonName", chrome);
        StringAssert.DoesNotContain("btn-close-frame", chrome);
        StringAssert.DoesNotContain("drag-area", chrome);

        string core = File.ReadAllText(CorePath);
        StringAssert.Contains("SkillLearnWindowCatalog.UxmlResource", core);
        StringAssert.DoesNotContain("btn-close-frame", core);
        StringAssert.DoesNotContain("drag-area", core);

        string helpers = File.ReadAllText(HelpersPath);
        StringAssert.Contains("SkillLearnWindowChrome.Apply", helpers);
        StringAssert.Contains("OnCenterScreen", helpers);
        StringAssert.DoesNotContain("btn-close-frame", helpers);
        StringAssert.DoesNotContain("drag-area", helpers);
    }
}