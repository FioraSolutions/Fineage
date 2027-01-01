using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>#3011 Batch 2: ActionWindow native il-native-* USS/UXML (ActionWnd popup + MainWnd embed).</summary>
public sealed class ActionWindowNativeUxml3011EditModeTests
{
    const string UxmlPath = "Assets/Resources/Data/UI/_Elements/Game/ActionWindow.uxml";
    const string StyleSheetAssetPath = "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss";
    const string HelpersPath = "Assets/Scripts/UI/Game/Action/ActionWindow.Helpers.cs";
    const string UiHelpersPath = "Assets/Scripts/UI/Game/Action/ActionWindow.Ui.Helpers.cs";
    const string LifecycleHelpersPath = "Assets/Scripts/UI/Game/Action/ActionWindow.Lifecycle.Helpers.cs";

    static VisualElement LoadActionRoot()
    {
        var uxml = Resources.Load<VisualTreeAsset>(ActionWindowCatalog.UxmlResource);
        Assert.IsNotNull(uxml, "ActionWindow.uxml must load from Resources");
        VisualElement root = uxml.Instantiate().Q("ActionWnd");
        Assert.IsNotNull(root, "ActionWnd root");
        return root;
    }

    [Test]
    public void Native_Action_uxml_has_no_inline_styles_or_window_template()
    {
        string text = File.ReadAllText(UxmlPath);
        Assert.IsFalse(text.Contains("style=\""), "ActionWindow.uxml must not use inline style attributes");
        StringAssert.DoesNotContain("WindowTemplate", text);
        StringAssert.DoesNotContain("<ui:Instance", text);
        StringAssert.DoesNotContain("action-window", text);
    }

    [Test]
    public void Native_Action_root_uses_il_native_window_class_and_slot_hosts()
    {
        VisualElement root = LoadActionRoot();
        Assert.IsTrue(root.ClassListContains(ActionWindowCatalog.NativeWindowClass));
        Assert.IsNotNull(root.Q("Content"));
        Assert.IsNotNull(root.Q("BasicSlots"));
        Assert.IsNotNull(root.Q("PartySlots"));
        Assert.IsNotNull(root.Q("SocialSlots"));
        Assert.IsNotNull(root.Q<Label>("BasicTitle"));
        Assert.IsNotNull(root.Q<Label>("PartyTitle"));
        Assert.IsNotNull(root.Q<Label>("SocialTitle"));
    }

    [Test]
    public void Native_Action_uss_declares_window_size_and_interior_art_via_resource()
    {
        string uss = File.ReadAllText(StyleSheetAssetPath);
        StringAssert.Contains(".il-native-action-window {", uss);
        string windowBlock = uss.Split(".il-native-action-window {")[1].Split('}')[0];
        StringAssert.Contains("width: 315px", windowBlock);
        StringAssert.Contains("height: 545px", windowBlock);
        StringAssert.Contains("Frame_DF_Large_Bg_Darker_Center_Alpha", uss);
        StringAssert.Contains(".il-native-action-content.il-native-action-embed", uss);
        StringAssert.Contains("#ActionsHost > .il-native-action-content", uss);
        StringAssert.DoesNotContain(".action-window-content", uss);
    }

    [Test]
    public void Native_Action_runtime_uses_title_chrome_not_legacy_frame_template()
    {
        string helpers = File.ReadAllText(HelpersPath);
        StringAssert.Contains("InterludeWindowTitleChrome.EnsureTitleBar", helpers);
        StringAssert.Contains("InterludeWindowTitleChrome.CloseButtonName", helpers);
        StringAssert.DoesNotContain("btn-close-frame", helpers);
        StringAssert.DoesNotContain("drag-area", helpers);

        string lifecycle = File.ReadAllText(LifecycleHelpersPath);
        StringAssert.Contains("ActionWindowCatalog.UxmlResource", lifecycle);
        StringAssert.Contains("OnCenterScreen", lifecycle);
        StringAssert.DoesNotContain("style.translate", lifecycle);

        string uiHelpers = File.ReadAllText(UiHelpersPath);
        StringAssert.Contains("il-native-action-embed", uiHelpers);
        StringAssert.DoesNotContain("body.style.left", uiHelpers);
        StringAssert.DoesNotContain("body.style.top", uiHelpers);
        StringAssert.DoesNotContain("body.style.width", uiHelpers);
    }
}