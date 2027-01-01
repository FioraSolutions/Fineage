using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>#3011 Batch 15: item/skill tooltips and clan detailed panel USS/UXML.</summary>
public sealed class GameNativeUxml3011Batch15EditModeTests
{
    const string StyleSheetAssetPath = "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss";

    static readonly string[] Batch15UxmlPaths =
    {
        "Assets/Resources/Data/UI/_Elements/Game/ToolTips/ToolTipWeapon.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/ToolTips/ToolTipArmor.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/ToolTips/ToolTipAccessories.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/ToolTips/ToolTipRequiredAccessories.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/ToolTips/ToolTipSkill.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/Clan/ClanDetailedInfo.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/Clan/DetailedContent/ClanInfoContent.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/Clan/DetailedContent/MemberInfoContent.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/Clan/DetailedContent/PrivilegesInfoContent.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/Clan/DetailedContent/RankingPrivilege.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/Clan/DetailedContent/MemberInfoElement/ChangeRank.uxml",
    };

    static void AssertNoInlineStyles(string uxmlPath)
    {
        string text = File.ReadAllText(uxmlPath);
        Assert.IsFalse(text.Contains("style=\""), uxmlPath + " must not use inline style attributes");
        StringAssert.DoesNotContain("WindowTemplate", text);
    }

    [Test]
    public void Batch15_Game_uxml_has_no_inline_styles()
    {
        foreach (string path in Batch15UxmlPaths)
            AssertNoInlineStyles(path);
    }

    [Test]
    public void Batch15_weapon_tooltip_keeps_stat_rows_and_il_native_classes()
    {
        var uxml = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/ToolTips/ToolTipWeapon");
        Assert.IsNotNull(uxml);
        VisualElement box = uxml.Instantiate().Q("BoxContent");
        Assert.IsNotNull(box);
        Assert.IsTrue(box.ClassListContains("il-native-tooltip-weapon-boxcontent"));
        Assert.IsNotNull(box.Q<Label>("nameWeapon"));
        Assert.IsNotNull(box.Q<Label>("physLabel"));
        Assert.IsNotNull(box.Q<Label>("descriptedLabel"));
    }

    [Test]
    public void Batch15_skill_tooltip_keeps_hp_mp_and_description()
    {
        var uxml = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/ToolTips/ToolTipSkill");
        Assert.IsNotNull(uxml);
        VisualElement box = uxml.Instantiate().Q("BoxContent");
        Assert.IsNotNull(box);
        Assert.IsTrue(box.ClassListContains("il-native-tooltip-skill-boxcontent"));
        Assert.IsNotNull(box.Q<Label>("nameSkill"));
        Assert.IsNotNull(box.Q<Label>("hpLabel"));
        Assert.IsNotNull(box.Q<Label>("descriptedLabel"));
    }

    [Test]
    public void Batch15_clan_info_and_change_rank_anchors_use_il_native_classes()
    {
        VisualElement clanInfo = Resources.Load<VisualTreeAsset>(
                "Data/UI/_Elements/Game/Clan/DetailedContent/ClanInfoContent")
            .Instantiate()
            .Q("content");
        Assert.IsNotNull(clanInfo);
        Assert.IsTrue(clanInfo.ClassListContains("il-native-clan-info-content-content"));
        Assert.IsNotNull(clanInfo.Q<Label>("titleLabel"));
        Assert.IsNotNull(clanInfo.Q<Button>("CancelButtonBox2"));

        VisualElement changeRank = Resources.Load<VisualTreeAsset>(
                "Data/UI/_Elements/Game/Clan/DetailedContent/MemberInfoElement/ChangeRank")
            .Instantiate()
            .Q("MemberInfoChangeRank");
        Assert.IsNotNull(changeRank);
        Assert.IsTrue(changeRank.ClassListContains("il-native-clan-change-rank-memberinfochangerank"));
        Assert.IsNotNull(changeRank.Q<DropdownField>("comboBox"));
        Assert.IsNotNull(changeRank.Q<Button>("OkRankButton"));
    }

    [Test]
    public void Batch15_uss_declares_anchor_classes_without_structural_pseudo_selectors()
    {
        string uss = File.ReadAllText(StyleSheetAssetPath);
        StringAssert.Contains("/* #3011 Batch 15:", uss);
        StringAssert.Contains(".il-native-tooltip-weapon-boxcontent {", uss);
        StringAssert.Contains(".il-native-tooltip-skill-boxcontent {", uss);
        StringAssert.Contains(".il-native-clan-detailed-info-content {", uss);
        StringAssert.Contains(".il-native-clan-detail-btn-base {", uss);
        StringAssert.DoesNotContain(":nth-child(", uss);
        StringAssert.DoesNotContain(":first-child", uss);
        StringAssert.DoesNotContain(":last-child", uss);
        StringAssert.DoesNotContain(":not(", uss);
    }
}