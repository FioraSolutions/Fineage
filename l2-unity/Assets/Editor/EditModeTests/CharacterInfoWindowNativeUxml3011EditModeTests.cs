using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>#3011 Batch 1: CharacterInfoWindow native il-native-* USS/UXML (MainWnd + DetailStatusWnd).</summary>
public sealed class CharacterInfoWindowNativeUxml3011EditModeTests
{
    const string UxmlPath = "Assets/Resources/Data/UI/_Elements/Game/CharacterInfoWindow.uxml";
    const string StyleSheetAssetPath = "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss";
    const string ValuesHelpersPath = "Assets/Scripts/UI/Game/CharacterInfoWindow.Values.Helpers.cs";
    const string HelpersPath = "Assets/Scripts/UI/Game/CharacterInfoWindow.Helpers.cs";
    const string TabsHelpersPath = "Assets/Scripts/UI/Game/CharacterInfoWindow.Tabs.Helpers.cs";
    const string RemovedChromePath = "Assets/Scripts/UI/Game/CharacterInfoWindow.Chrome.cs";

    static VisualElement LoadMainWnd()
    {
        var uxml = Resources.Load<VisualTreeAsset>(CharacterInfoWindowCatalog.UxmlResource);
        Assert.IsNotNull(uxml, "CharacterInfoWindow.uxml must load from Resources");
        VisualElement root = uxml.Instantiate().Q("MainWnd");
        Assert.IsNotNull(root, "MainWnd root");
        return root;
    }

    [Test]
    public void Native_CharacterInfo_uxml_has_no_inline_styles_or_legacy_interlude_classes()
    {
        string text = File.ReadAllText(UxmlPath);
        Assert.IsFalse(text.Contains("style=\""), "CharacterInfoWindow.uxml must not use inline style attributes");
        StringAssert.DoesNotContain("status-interlude", text);
        StringAssert.DoesNotContain("status-mainwnd", text);
        StringAssert.DoesNotContain("status-bar-fill", text);
    }

    [Test]
    public void Native_CharacterInfo_root_uses_il_native_window_class_and_mainwnd_tabs()
    {
        VisualElement root = LoadMainWnd();
        Assert.IsTrue(root.ClassListContains(CharacterInfoWindowCatalog.NativeWindowClass));
        Assert.IsNotNull(root.Q("MainWndTabs"));
        Assert.IsNotNull(root.Q("DetailStatusWnd"));
        Assert.IsNotNull(root.Q("SkillsHost"));
        Assert.IsNotNull(root.Q("QuestHost"));
        for (int i = 1; i <= 5; i++)
            Assert.IsNotNull(root.Q<Button>($"MainWndTab{i}"), "tab " + i);
    }

    /// <summary>All five MainWnd tab bodies: Status panel + four host roots for embedded UXML/code views.</summary>
    [Test]
    public void Native_CharacterInfo_five_tab_panels_use_native_hosts()
    {
        VisualElement root = LoadMainWnd();
        Assert.IsTrue(root.Q("DetailStatusWnd").ClassListContains("il-native-charinfo-detail"));
        Assert.IsTrue(root.Q("SkillsHost").ClassListContains("il-native-charinfo-panel-host"));
        Assert.IsTrue(root.Q("ActionsHost").ClassListContains("il-native-charinfo-panel-host"));
        Assert.IsTrue(root.Q("ClanHost").ClassListContains("il-native-charinfo-panel-host"));
        Assert.IsTrue(root.Q("QuestHost").ClassListContains("il-native-charinfo-panel-host"));
    }

    [Test]
    public void Native_CharacterInfo_embedded_tab_uxml_uses_il_native_window_classes()
    {
        string skillList = File.ReadAllText("Assets/Resources/Data/UI/_Elements/Game/SkillLearn/SkillListWindow.uxml");
        StringAssert.Contains("il-native-skill-list-window", skillList);
        StringAssert.Contains("il-native-skill-list-content", skillList);

        string actionWnd = File.ReadAllText("Assets/Resources/Data/UI/_Elements/Game/ActionWindow.uxml");
        StringAssert.Contains(ActionWindowCatalog.NativeWindowClass, actionWnd);
        StringAssert.Contains(ActionWindowCatalog.ContentClass, actionWnd);

        string uss = File.ReadAllText(StyleSheetAssetPath);
        StringAssert.Contains(".il-native-character-info-window #SkillsHost > .il-native-skill-list-content", uss);
        StringAssert.Contains(".il-native-character-info-window #ActionsHost > .il-native-action-content", uss);
    }

    [Test]
    public void Native_CharacterInfo_gauges_use_percent_fill_hosts()
    {
        VisualElement root = LoadMainWnd();
        Assert.IsTrue(root.Q("HpGauge").ClassListContains("l2-bar-percent-fill"));
        Assert.IsTrue(root.Q("MpGauge").ClassListContains("l2-bar-percent-fill"));
        Assert.IsTrue(root.Q("CpGaugeB").ClassListContains("l2-bar-percent-fill"));
        Assert.IsTrue(root.Q("ExpGauge").ClassListContains("l2-bar-percent-fill"));
        Assert.IsTrue(root.Q("WeightGauge").ClassListContains("l2-bar-percent-fill"));
        Assert.IsNotNull(root.Q("HpBar"));
        Assert.IsNotNull(root.Q("WeightBar"));
    }

    [Test]
    public void Native_CharacterInfo_uss_declares_window_size_and_interlude_art_via_resource()
    {
        string uss = File.ReadAllText(StyleSheetAssetPath);
        StringAssert.Contains(".il-native-character-info-window {", uss);
        StringAssert.Contains("width: 256px", uss.Split(".il-native-character-info-window {")[1].Split('}')[0]);
        StringAssert.Contains("height: 396px", uss.Split(".il-native-character-info-window {")[1].Split('}')[0]);
        StringAssert.Contains("Status_Interlude_MyInfo_Back", uss);
        StringAssert.Contains("Status_Interlude_MainWndTabBack", uss);
        StringAssert.Contains("#MainWndTab1.il-native-charinfo-tab-active", uss);
        StringAssert.DoesNotContain(".character-info-window.status-interlude-root", uss);
    }

    [Test]
    public void Native_CharacterInfo_runtime_does_not_paint_chrome_or_use_legacy_tab_class()
    {
        Assert.IsFalse(File.Exists(RemovedChromePath), "CharacterInfoWindow.Chrome.cs must stay deleted");
        string helpers = File.ReadAllText(HelpersPath);
        StringAssert.DoesNotContain("ApplyInterludeTextures", helpers);
        StringAssert.Contains("InterludeWindowTitleChrome.EnsureTitleBar", helpers);
        string tabs = File.ReadAllText(TabsHelpersPath);
        StringAssert.DoesNotContain("Paint(", tabs);
        StringAssert.Contains("il-native-charinfo-tab-active", tabs);
        string values = File.ReadAllText(ValuesHelpersPath);
        StringAssert.DoesNotContain("SetFillFixed", values);
        StringAssert.DoesNotContain("TrySetResourcesBackground", values);
        StringAssert.Contains("L2ResourceBarView.SetFill", values);
    }
}