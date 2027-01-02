using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>#3011 Batch 17 (final): last 12 deferred Game/**/*.uxml il-native-* migrations.</summary>
public sealed class GameNativeUxml3011Batch17EditModeTests
{
    const string StyleSheetAssetPath = "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss";

    static readonly string[] Batch17UxmlPaths =
    {
        "Assets/Resources/Data/UI/_Elements/Game/Chat/MessageLabelTemplate.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/ItemEnchant/EnchantWindow.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/JoinPartyWindow.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/Map/MapWindow.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/PetStatusWindow.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/PetWindow.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/SkillLearn/TabActive.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/SkillLearn/TabPassive.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/Skillbar/SkillBarHorizontal.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/Skillbar/SkillBarVertical.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/TradeRequestWindow.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/TradeWindow.uxml",
    };

    static void AssertNoInlineStyles(string uxmlPath)
    {
        string text = File.ReadAllText(uxmlPath);
        Assert.IsFalse(text.Contains("style=\""), uxmlPath + " must not use inline style attributes");
        StringAssert.DoesNotContain("WindowTemplate", text);
    }

    [Test]
    public void Batch17_all_deferred_Game_uxml_has_il_native_and_no_inline_styles()
    {
        foreach (string path in Batch17UxmlPaths)
        {
            string text = File.ReadAllText(path);
            StringAssert.Contains("il-native-", text);
            AssertNoInlineStyles(path);
        }
    }

    [Test]
    public void Batch17_message_label_keeps_chat_content_and_text_name()
    {
        VisualElement label = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/Chat/MessageLabelTemplate")
            .Instantiate()
            .Q<Label>("Text");
        Assert.IsNotNull(label);
        Assert.IsTrue(label.ClassListContains("chat-content"));
        Assert.IsTrue(label.ClassListContains("il-native-chat-message-label"));
    }

    [Test]
    public void Batch17_skill_list_tab_templates_keep_row_hosts()
    {
        VisualElement active = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/SkillLearn/TabActive")
            .Instantiate()
            .Q("Window");
        Assert.IsNotNull(active);
        Assert.IsTrue(active.ClassListContains("skills-tab-root"));
        Assert.IsTrue(active.ClassListContains("il-native-skill-list-tab-root"));
        Assert.IsTrue(active.ClassListContains("il-native-skill-list-tab-active"));
        Assert.IsNotNull(active.Q("RowPhysical"));
        Assert.IsNotNull(active.Q("RowMagical"));

        VisualElement passive = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/SkillLearn/TabPassive")
            .Instantiate()
            .Q("Window");
        Assert.IsNotNull(passive);
        Assert.IsTrue(passive.ClassListContains("il-native-skill-list-tab-passive"));
        Assert.IsNotNull(passive.Q("RowAbility"));
        Assert.IsNotNull(passive.Q("RowSubject"));
    }

    [Test]
    public void Batch17_skillbar_variants_keep_legacy_layout_classes()
    {
        VisualElement horizontal = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/Skillbar/SkillBarHorizontal")
            .Instantiate()
            .Q("SkillBar1");
        Assert.IsNotNull(horizontal);
        Assert.IsTrue(horizontal.ClassListContains("skillbar-horizontal"));
        Assert.IsTrue(horizontal.ClassListContains("il-native-skillbar-horizontal"));
        Assert.IsNotNull(horizontal.Q("SlotAnchor12"));

        VisualElement vertical = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/Skillbar/SkillBarVertical")
            .Instantiate()
            .Q("SkillBar1");
        Assert.IsNotNull(vertical);
        Assert.IsTrue(vertical.ClassListContains("skillbar-vertical"));
        Assert.IsTrue(vertical.ClassListContains("il-native-skillbar-vertical"));
    }

    [Test]
    public void Batch17_layout_hosts_expose_expected_roots()
    {
        VisualElement enchant = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/ItemEnchant/EnchantWindow")
            .Instantiate()
            .Q("ItemEnchantWnd");
        Assert.IsNotNull(enchant);
        Assert.IsTrue(enchant.ClassListContains("il-native-item-enchant-window"));

        VisualElement trade = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/TradeWindow")
            .Instantiate()
            .Q("TradeWnd");
        Assert.IsNotNull(trade);
        Assert.IsTrue(trade.ClassListContains("il-native-trade-window"));

        VisualElement minimap = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/Map/MapWindow")
            .Instantiate()
            .Q("MinimapWnd");
        Assert.IsNotNull(minimap);
        Assert.IsTrue(minimap.ClassListContains("il-native-minimap-window"));
        Assert.IsNotNull(minimap.Q("map-host"));
        Assert.IsTrue(minimap.Q("map-host").ClassListContains("il-native-minimap-map-host"));

        VisualElement petStatus = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/PetStatusWindow")
            .Instantiate()
            .Q("PetStatusWnd");
        Assert.IsNotNull(petStatus);
        Assert.IsTrue(petStatus.ClassListContains("pet-status-window"));
        Assert.IsTrue(petStatus.ClassListContains("il-native-pet-status-window"));

        VisualElement petWnd = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/PetWindow")
            .Instantiate()
            .Q("PetWndHost");
        Assert.IsNotNull(petWnd);
        Assert.IsTrue(petWnd.ClassListContains("pet-window"));
        Assert.IsTrue(petWnd.ClassListContains("il-native-pet-window"));
    }

    [Test]
    public void Batch17_uss_declares_anchor_classes_without_structural_pseudo_selectors()
    {
        string uss = File.ReadAllText(StyleSheetAssetPath);
        StringAssert.Contains("/* #3011 Batch 17:", uss);
        StringAssert.Contains(".il-native-chat-message-label {", uss);
        StringAssert.Contains(".il-native-item-enchant-window {", uss);
        StringAssert.Contains(".il-native-trade-window {", uss);
        StringAssert.Contains(".il-native-minimap-map-host {", uss);
        StringAssert.Contains(".il-native-skillbar-horizontal,", uss);
        StringAssert.DoesNotContain(":nth-child(", uss);
        StringAssert.DoesNotContain(":first-child", uss);
        StringAssert.DoesNotContain(":last-child", uss);
        StringAssert.DoesNotContain(":not(", uss);
    }
}