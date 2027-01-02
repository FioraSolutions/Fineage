using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>#3011 Batch 9: DescriptionSkillWindow native il-native-* USS/UXML (skill learn description popup).</summary>
public sealed class DescriptionSkillWindowNativeUxml3011EditModeTests
{
    const string UxmlPath = "Assets/Resources/Data/UI/_Elements/Game/SkillLearn/Learn/DescriptionSkillWindow.uxml";
    const string StyleSheetAssetPath = "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss";
    const string ChromePath = "Assets/Scripts/UI/Game/SkillLearn/Learn/DescriptionSkillWindowChrome.cs";
    const string CorePath = "Assets/Scripts/UI/Game/SkillLearn/Learn/DescriptionSkillWindow.Core.cs";
    const string HelpersPath = "Assets/Scripts/UI/Game/SkillLearn/Learn/DescriptionSkillWindow.Helpers.cs";

    static VisualElement LoadDescriptionSkillRoot()
    {
        var uxml = Resources.Load<VisualTreeAsset>(DescriptionSkillWindowCatalog.UxmlResource);
        Assert.IsNotNull(uxml, "DescriptionSkillWindow.uxml must load from Resources");
        VisualElement root = uxml.Instantiate().Q("DescriptionSkillWnd");
        Assert.IsNotNull(root, "DescriptionSkillWnd root");
        return root;
    }

    [Test]
    public void Native_DescriptionSkill_uxml_has_no_inline_styles_or_window_template()
    {
        string text = File.ReadAllText(UxmlPath);
        Assert.IsFalse(text.Contains("style=\""), "DescriptionSkillWindow.uxml must not use inline style attributes");
        StringAssert.DoesNotContain("WindowTemplate", text);
        StringAssert.DoesNotContain("<ui:Instance", text);
        StringAssert.DoesNotContain("DefaultSkillLearn", text);
    }

    [Test]
    public void Native_DescriptionSkill_root_uses_il_native_window_class_and_learn_controls()
    {
        VisualElement root = LoadDescriptionSkillRoot();
        Assert.IsTrue(root.ClassListContains(DescriptionSkillWindowCatalog.NativeWindowClass));
        Assert.IsNotNull(root.Q("Content"));
        Assert.IsTrue(root.Q("Content").ClassListContains(DescriptionSkillWindowCatalog.ContentClass));
        Assert.IsNotNull(root.Q<Label>("skillNameLabel"));
        Assert.IsNotNull(root.Q<Label>("skillDescription"));
        Assert.IsNotNull(root.Q<Label>("spLabel"));
        Assert.IsNotNull(root.Q<Label>("spCount"));
        Assert.IsNotNull(root.Q<Button>("LearnButton"));
        Assert.IsNotNull(root.Q<Button>("BackButton"));
        Assert.IsNotNull(root.Q("RequiredItem"));
        Assert.IsNotNull(root.Q("animelement"));
    }

    [Test]
    public void Native_DescriptionSkill_uss_declares_window_size_and_panel_backgrounds()
    {
        string uss = File.ReadAllText(StyleSheetAssetPath);
        StringAssert.Contains(".il-native-skill-desc-window {", uss);
        string windowBlock = uss.Split(".il-native-skill-learn-window,")[1].Split('}')[0];
        StringAssert.Contains("width: 290px", windowBlock);
        StringAssert.Contains("height: 400px", windowBlock);
        StringAssert.Contains(".il-native-skill-desc-back-upper", uss);
        StringAssert.Contains(".il-native-skill-desc-back-mid", uss);
        StringAssert.Contains(".il-native-skill-desc-action-btn", uss);
    }

    [Test]
    public void Native_DescriptionSkill_runtime_uses_title_chrome_not_legacy_frame_template()
    {
        string chrome = File.ReadAllText(ChromePath);
        StringAssert.Contains("InterludeWindowTitleChrome.EnsureTitleBar", chrome);
        StringAssert.Contains("InterludeWindowTitleChrome.CloseButtonName", chrome);
        StringAssert.DoesNotContain("btn-close-frame", chrome);
        StringAssert.DoesNotContain("drag-area", chrome);

        string core = File.ReadAllText(CorePath);
        StringAssert.Contains("DescriptionSkillWindowCatalog.UxmlResource", core);
        StringAssert.Contains("DescriptionSkillWindowChrome.Apply", core);
        StringAssert.Contains("OnCenterScreen", core);
        StringAssert.DoesNotContain("btn-close-frame", core);
        StringAssert.DoesNotContain("drag-area", core);

        string helpers = File.ReadAllText(HelpersPath);
        StringAssert.DoesNotContain("btn-close-frame", helpers);
        StringAssert.DoesNotContain("drag-area", helpers);
    }
}