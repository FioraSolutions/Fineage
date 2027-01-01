using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>#3011 Batch 14: Skillbar, skill tab header, clan shell, and tooltip fragment USS/UXML.</summary>
public sealed class TooltipsNativeUxml3011Batch14EditModeTests
{
    const string StyleSheetAssetPath = "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss";

    static readonly string[] Batch14UxmlPaths =
    {
        "Assets/Resources/Data/UI/_Elements/Game/SkillLearn/SkillTabHeader.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/Skillbar/SkillbarWindow.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/ToolTips/ToolTipObject.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/ToolTips/ToolTipString.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/ToolTips/ToolTipSimple.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/ToolTips/ToolTipAbnormalStatus.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/ToolTips/Elements/SetsElements.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/ToolTips/Elements/SetsEffectNameElements.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/Clan/ClanWindow.uxml",
    };

    static void AssertNoInlineStyles(string uxmlPath)
    {
        string text = File.ReadAllText(uxmlPath);
        Assert.IsFalse(text.Contains("style=\""), uxmlPath + " must not use inline style attributes");
        StringAssert.DoesNotContain("WindowTemplate", text);
    }

    [Test]
    public void Batch14_Game_uxml_has_no_inline_styles()
    {
        foreach (string path in Batch14UxmlPaths)
            AssertNoInlineStyles(path);
    }

    [Test]
    public void Batch14_tooltip_simple_keeps_control_names_and_il_native_classes()
    {
        var uxml = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/ToolTips/ToolTipSimple");
        Assert.IsNotNull(uxml);
        VisualElement box = uxml.Instantiate().Q("BoxContent");
        Assert.IsNotNull(box);
        Assert.IsTrue(box.ClassListContains("il-native-tooltip-simple-boxcontent"));
        Assert.IsNotNull(box.Q<Label>("name"));
        Assert.IsNotNull(box.Q<Label>("descriptedLabel"));
    }

    [Test]
    public void Batch14_tooltip_string_keeps_enchant_name_and_grade()
    {
        var uxml = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/ToolTips/ToolTipString");
        Assert.IsNotNull(uxml);
        VisualElement box = uxml.Instantiate().Q("BoxContent");
        Assert.IsNotNull(box);
        Assert.IsNotNull(box.Q<Label>("enchant"));
        Assert.IsNotNull(box.Q<Label>("name"));
        Assert.IsNotNull(box.Q(name: "grade"));
    }

    [Test]
    public void Batch14_abnormal_tooltip_keeps_rows_and_labels()
    {
        var uxml = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/ToolTips/ToolTipAbnormalStatus");
        Assert.IsNotNull(uxml);
        VisualElement root = uxml.Instantiate().Q("BoxContent");
        Assert.IsNotNull(root);
        Assert.IsTrue(root.ClassListContains("il-native-abnormal-tooltip-boxcontent"));
        Assert.IsNotNull(root.Q<Label>("abnormalName"));
        Assert.IsNotNull(root.Q<Label>("abnormalDesc"));
        Assert.IsNotNull(root.Q("levelRow"));
        Assert.IsNotNull(root.Q("remainRow"));
    }

    [Test]
    public void Batch14_sets_fragments_keep_named_roots()
    {
        VisualElement sets = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/ToolTips/Elements/SetsElements")
            .Instantiate()
            .Q("setsElements");
        Assert.IsNotNull(sets);
        Assert.IsTrue(sets.ClassListContains("il-native-tooltip-sets-setselements"));
        Assert.IsNotNull(sets.Q<Label>("labelSetHeader"));
        Assert.IsNotNull(sets.Q("listSets"));

        VisualElement effect = Resources.Load<VisualTreeAsset>(
                "Data/UI/_Elements/Game/ToolTips/Elements/SetsEffectNameElements")
            .Instantiate()
            .Q("setsEffect");
        Assert.IsNotNull(effect);
        Assert.IsTrue(effect.ClassListContains("il-native-tooltip-set-effect-setseffect"));
        Assert.IsNotNull(effect.Q<Label>("labelSetName"));
        Assert.IsNotNull(effect.Q<Label>("labelSetText"));
    }

    [Test]
    public void Batch14_clan_shell_and_skillbar_anchors_use_il_native_classes()
    {
        VisualElement clan = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/Clan/ClanWindow").Instantiate();
        VisualElement panels = clan.Q("2Panels");
        Assert.IsNotNull(panels);
        Assert.IsTrue(panels.ClassListContains("il-native-clan-shell-2panels"));
        Assert.IsNotNull(clan.Q(name: "detailedInfo"));
        Assert.IsNotNull(clan.Q(name: "masterClan"));

        VisualElement skillbar = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/Skillbar/SkillbarWindow")
            .Instantiate()
            .Q("SkillbarWindow");
        Assert.IsNotNull(skillbar);
        VisualElement vertical = skillbar.Q("SkillbarContainerVertical");
        Assert.IsNotNull(vertical);
        Assert.IsTrue(vertical.ClassListContains("il-native-ui-hidden"));

        VisualElement tab = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/SkillLearn/SkillTabHeader")
            .Instantiate()
            .Q("Tab");
        Assert.IsNotNull(tab);
        Assert.IsNotNull(tab.Q(className: "il-native-skill-tab-header-label"));
    }

    [Test]
    public void Batch14_uss_declares_anchor_classes_without_structural_pseudo_selectors()
    {
        string uss = File.ReadAllText(StyleSheetAssetPath);
        StringAssert.Contains("/* #3011 Batch 14:", uss);
        StringAssert.Contains(".il-native-tooltip-simple-boxcontent {", uss);
        StringAssert.Contains(".il-native-clan-shell-detailedinfo {", uss);
        StringAssert.Contains(".il-native-abnormal-tooltip-boxcontent {", uss);
        StringAssert.Contains(".il-native-ui-hidden {", uss);
        StringAssert.DoesNotContain(":nth-child(", uss);
        StringAssert.DoesNotContain(":first-child", uss);
        StringAssert.DoesNotContain(":last-child", uss);
        StringAssert.DoesNotContain(":not(", uss);
    }
}