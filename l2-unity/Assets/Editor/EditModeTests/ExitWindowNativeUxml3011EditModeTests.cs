using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>#3011 Batch 8: ExitWindow native il-native-* USS/UXML (Play Report / exit-restart popup).</summary>
public sealed class ExitWindowNativeUxml3011EditModeTests
{
    const string UxmlPath = "Assets/Resources/Data/UI/_Elements/Game/ExitWindow.uxml";
    const string StyleSheetAssetPath = "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss";
    const string ChromePath = "Assets/Scripts/UI/Game/Exit/ExitWindowChrome.cs";
    const string CorePath = "Assets/Scripts/UI/Game/Exit/ExitWindow.Core.cs";
    const string HelpersPath = "Assets/Scripts/UI/Game/Exit/ExitWindow.Helpers.cs";

    static VisualElement LoadExitRoot()
    {
        var uxml = Resources.Load<VisualTreeAsset>(ExitWindowCatalog.UxmlResource);
        Assert.IsNotNull(uxml, "ExitWindow.uxml must load from Resources");
        VisualElement root = uxml.Instantiate().Q("ExitWnd");
        Assert.IsNotNull(root, "ExitWnd root");
        return root;
    }

    [Test]
    public void Native_Exit_uxml_has_no_inline_styles_or_window_template()
    {
        string text = File.ReadAllText(UxmlPath);
        Assert.IsFalse(text.Contains("style=\""), "ExitWindow.uxml must not use inline style attributes");
        StringAssert.DoesNotContain("WindowTemplate", text);
        StringAssert.DoesNotContain("<ui:Instance", text);
        StringAssert.DoesNotContain("exit-window", text);
    }

    [Test]
    public void Native_Exit_root_uses_il_native_window_class_and_play_report_controls()
    {
        VisualElement root = LoadExitRoot();
        Assert.IsTrue(root.ClassListContains(ExitWindowCatalog.NativeWindowClass));
        Assert.IsNotNull(root.Q("ContentContainer"));
        Assert.IsTrue(root.Q("ContentContainer").ClassListContains(ExitWindowCatalog.ContentClass));
        Assert.IsNotNull(root.Q<Label>("CountExp"));
        Assert.IsNotNull(root.Q<Label>("CountAdena"));
        Assert.IsNotNull(root.Q<Label>("CountItem"));
        Assert.IsNotNull(root.Q<Button>("InitializeButton"));
        Assert.IsNotNull(root.Q<Button>("ExitButton"));
        Assert.IsNotNull(root.Q<Button>("RestartButton"));
        Assert.IsNotNull(root.Q<Button>("CancelButton"));
    }

    [Test]
    public void Native_Exit_uss_declares_window_size_and_panel_backgrounds()
    {
        string uss = File.ReadAllText(StyleSheetAssetPath);
        StringAssert.Contains(".il-native-exit-window {", uss);
        string windowBlock = uss.Split(".il-native-exit-window {")[1].Split('}')[0];
        StringAssert.Contains("width: 240px", windowBlock);
        StringAssert.Contains("height: 336px", windowBlock);
        StringAssert.Contains("Frame_DF_Large_Bg_Darker_Center_Alpha", uss);
        StringAssert.Contains(".il-native-exit-info-row-title", uss);
        StringAssert.Contains(".il-native-exit-button-icon-power", uss);
    }

    [Test]
    public void Native_Exit_runtime_uses_title_chrome_not_legacy_frame_template()
    {
        string chrome = File.ReadAllText(ChromePath);
        StringAssert.Contains("InterludeWindowTitleChrome.EnsureTitleBar", chrome);
        StringAssert.Contains("InterludeWindowTitleChrome.CloseButtonName", chrome);
        StringAssert.DoesNotContain("btn-close-frame", chrome);
        StringAssert.DoesNotContain("drag-area", chrome);

        string core = File.ReadAllText(CorePath);
        StringAssert.Contains("ExitWindowCatalog.UxmlResource", core);
        StringAssert.Contains("ExitWindowChrome.Apply", core);
        StringAssert.DoesNotContain("btn-close-frame", core);
        StringAssert.DoesNotContain("drag-area", core);

        string helpers = File.ReadAllText(HelpersPath);
        StringAssert.Contains("OnCenterScreen", helpers);
        StringAssert.Contains("InterludeWindowTitleChrome.SetRuntimeWindowTitle", helpers);
        StringAssert.DoesNotContain("btn-close-frame", helpers);
        StringAssert.DoesNotContain("drag-area", helpers);
    }
}