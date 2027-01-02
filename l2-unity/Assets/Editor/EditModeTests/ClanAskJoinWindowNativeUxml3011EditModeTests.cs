using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>#3011 Batch 5: ClanAskJoinWindow native il-native-* USS/UXML (clan invitation popup).</summary>
public sealed class ClanAskJoinWindowNativeUxml3011EditModeTests
{
    const string UxmlPath = "Assets/Resources/Data/UI/_Elements/Game/ClanAskJoinWindow.uxml";
    const string StyleSheetAssetPath = "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss";
    const string ChromePath = "Assets/Scripts/UI/Game/Clan/ClanAskJoinWindowChrome.cs";
    const string LifecycleHelpersPath = "Assets/Scripts/UI/Game/Clan/ClanAskJoinWindow.Lifecycle.Helpers.cs";

    static VisualElement LoadClanAskJoinRoot()
    {
        var uxml = Resources.Load<VisualTreeAsset>(ClanAskJoinWindowCatalog.UxmlResource);
        Assert.IsNotNull(uxml, "ClanAskJoinWindow.uxml must load from Resources");
        VisualElement root = uxml.Instantiate().Q("ClanAskJoinWnd");
        Assert.IsNotNull(root, "ClanAskJoinWnd root");
        return root;
    }

    [Test]
    public void Native_ClanAskJoin_uxml_has_no_inline_styles_or_window_template()
    {
        string text = File.ReadAllText(UxmlPath);
        Assert.IsFalse(text.Contains("style=\""), "ClanAskJoinWindow.uxml must not use inline style attributes");
        StringAssert.DoesNotContain("WindowTemplate", text);
        StringAssert.DoesNotContain("<ui:Instance", text);
    }

    [Test]
    public void Native_ClanAskJoin_root_uses_il_native_window_class_and_invite_controls()
    {
        VisualElement root = LoadClanAskJoinRoot();
        Assert.IsTrue(root.ClassListContains(ClanAskJoinWindowCatalog.NativeWindowClass));
        Assert.IsNotNull(root.Q("content"));
        Assert.IsTrue(root.Q("content").ClassListContains(ClanAskJoinWindowCatalog.ContentClass));
        Assert.IsNotNull(root.Q<Label>("invitationText"));
        Assert.IsNotNull(root.Q("ProgressGauge"));
        Assert.IsNotNull(root.Q("ProgressBg"));
        Assert.IsNotNull(root.Q<Button>("YesButton"));
        Assert.IsNotNull(root.Q<Button>("NoButton"));
    }

    [Test]
    public void Native_ClanAskJoin_uss_declares_window_size_and_earth_gauge_art()
    {
        string uss = File.ReadAllText(StyleSheetAssetPath);
        StringAssert.Contains(".il-native-clan-ask-join-window {", uss);
        string windowBlock = uss.Split(".il-native-clan-ask-join-window {")[1].Split('}')[0];
        StringAssert.Contains("width: 300px", windowBlock);
        StringAssert.Contains("height: 180px", windowBlock);
        StringAssert.Contains("Gauge_DF_Attribute_Earth_Left", uss);
        StringAssert.Contains(".il-native-clan-ask-join-progress-gauge", uss);
    }

    [Test]
    public void Native_ClanAskJoin_runtime_uses_title_chrome_not_legacy_frame_template()
    {
        string chrome = File.ReadAllText(ChromePath);
        StringAssert.Contains("InterludeWindowTitleChrome.EnsureTitleBar", chrome);
        StringAssert.Contains("InterludeWindowTitleChrome.CloseButtonName", chrome);
        StringAssert.DoesNotContain("btn-close-frame", chrome);
        StringAssert.DoesNotContain("drag-area", chrome);

        string lifecycle = File.ReadAllText(LifecycleHelpersPath);
        StringAssert.Contains("ClanAskJoinWindowCatalog.UxmlResource", lifecycle);
        StringAssert.Contains("ClanAskJoinWindowChrome.Apply", lifecycle);
        StringAssert.Contains("OnCenterScreen", lifecycle);
        StringAssert.DoesNotContain("btn-close-frame", lifecycle);
        StringAssert.DoesNotContain("drag-area", lifecycle);
    }
}