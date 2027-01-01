using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>#3011 Batch 11: MasterClanWindow native il-native-* USS/UXML (clan manor left panel).</summary>
public sealed class MasterClanWindowNativeUxml3011EditModeTests
{
    const string UxmlPath = "Assets/Resources/Data/UI/_Elements/Game/Clan/MasterClanWindow.uxml";
    const string StyleSheetAssetPath = "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss";
    const string ChromePath = "Assets/Scripts/UI/Game/Clan/MasterClan/MasterClanWindowChrome.cs";
    const string LifecycleHelpersPath = "Assets/Scripts/UI/Game/Clan/ClanWindow.Lifecycle.Helpers.cs";

    static VisualElement LoadMasterClanRoot()
    {
        var uxml = Resources.Load<VisualTreeAsset>(MasterClanWindowCatalog.UxmlResource);
        Assert.IsNotNull(uxml, "MasterClanWindow.uxml must load from Resources");
        VisualElement root = uxml.Instantiate().Q("MasterClanWnd");
        Assert.IsNotNull(root, "MasterClanWnd root");
        return root;
    }

    [Test]
    public void Native_MasterClan_uxml_has_no_inline_styles_or_window_template()
    {
        string text = File.ReadAllText(UxmlPath);
        Assert.IsFalse(text.Contains("style=\""), "MasterClanWindow.uxml must not use inline style attributes");
        StringAssert.DoesNotContain("WindowTemplate", text);
        StringAssert.DoesNotContain("<ui:Instance", text);
        StringAssert.DoesNotContain("inventory-window", text);
        StringAssert.DoesNotContain("quantity-window", text);
    }

    [Test]
    public void Native_MasterClan_root_uses_il_native_window_class_and_clan_controls()
    {
        VisualElement root = LoadMasterClanRoot();
        Assert.IsTrue(root.ClassListContains(MasterClanWindowCatalog.NativeWindowClass));
        Assert.IsNotNull(root.Q("contentMasterClan"));
        Assert.IsTrue(root.Q("contentMasterClan").ClassListContains(MasterClanWindowCatalog.ContentClass));
        Assert.IsNotNull(root.Q<DropdownField>("clanComboBox"));
        Assert.IsNotNull(root.Q("TableList"));
        Assert.IsTrue(root.Q("TableList").ClassListContains("master-table-list"));
        Assert.IsNotNull(root.Q<Label>("labelClanName"));
        Assert.IsNotNull(root.Q<Label>("labelLeaderName"));
        Assert.IsNotNull(root.Q<Button>("MemberButton"));
        Assert.IsNotNull(root.Q<Button>("LeaveButton"));
        Assert.IsNotNull(root.Q<Button>("EditCrestButton"));
    }

    [Test]
    public void Native_MasterClan_uss_declares_window_size_and_panel_back_art()
    {
        string uss = File.ReadAllText(StyleSheetAssetPath);
        StringAssert.Contains(".il-native-master-clan-window {", uss);
        string windowBlock = uss.Split(".il-native-master-clan-window {")[1].Split('}')[0];
        StringAssert.Contains("width: 281px", windowBlock);
        StringAssert.Contains("height: 450px", windowBlock);
        StringAssert.Contains(".il-native-master-clan-table-list", uss);
        StringAssert.Contains("Frame_DF_Large_Bg_Darker_Center_Alpha", uss);
        StringAssert.Contains("PConline_down", uss);
    }

    [Test]
    public void Native_MasterClan_runtime_uses_title_chrome_not_legacy_frame_template()
    {
        string chrome = File.ReadAllText(ChromePath);
        StringAssert.Contains("InterludeWindowTitleChrome.EnsureTitleBar", chrome);
        StringAssert.Contains("InterludeWindowTitleChrome.CloseButtonName", chrome);
        StringAssert.DoesNotContain("btn-close-frame", chrome);
        StringAssert.DoesNotContain("drag-area", chrome);

        string lifecycle = File.ReadAllText(LifecycleHelpersPath);
        StringAssert.Contains("MasterClanWindowChrome.Apply", lifecycle);
        StringAssert.DoesNotContain("btn-close-frame", lifecycle);
        StringAssert.DoesNotContain("drag-area", lifecycle);
    }
}