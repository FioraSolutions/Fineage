using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>#3011 Batch 16 (final): zero inline styles / WindowTemplate across all Game UXML.</summary>
public sealed class GameNativeUxml3011Batch16EditModeTests
{
    const string GameUxmlRoot = "Assets/Resources/Data/UI/_Elements/Game";
    const string StyleSheetAssetPath = "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss";

    static string[] AllGameUxmlPaths() =>
        Directory.GetFiles(GameUxmlRoot, "*.uxml", SearchOption.AllDirectories)
            .Select(p => p.Replace('\\', '/'))
            .OrderBy(p => p, System.StringComparer.Ordinal)
            .ToArray();

    static void AssertNoInlineStylesOrWindowTemplate(string uxmlPath)
    {
        string text = File.ReadAllText(uxmlPath);
        Assert.IsFalse(text.Contains("style=\""), uxmlPath + " must not use inline style attributes");
        StringAssert.DoesNotContain("WindowTemplate", text);
    }

    [Test]
    public void Batch16_all_Game_uxml_has_no_inline_styles_or_window_template()
    {
        string[] paths = AllGameUxmlPaths();
        Assert.Greater(paths.Length, 0, "Expected Game/**/*.uxml under " + GameUxmlRoot);
        foreach (string path in paths)
            AssertNoInlineStylesOrWindowTemplate(path);
    }

    [Test]
    public void Batch16_change_title_keeps_input_and_title_buttons()
    {
        var uxml = Resources.Load<VisualTreeAsset>(
            "Data/UI/_Elements/Game/Clan/DetailedContent/MemberInfoElement/ChangeTitle");
        Assert.IsNotNull(uxml);
        VisualElement root = uxml.Instantiate().Q("MemberInfoChangeRank");
        Assert.IsNotNull(root);
        Assert.IsTrue(root.ClassListContains("il-native-clan-change-title-memberinfochangerank"));
        Assert.IsNotNull(root.Q<TextField>("userInputField"));
        Assert.IsNotNull(root.Q<Button>("OkTitleButton"));
        Assert.IsNotNull(root.Q<Button>("DelTitleButton"));
    }

    [Test]
    public void Batch16_system_message_dialog_keeps_label_and_buttons()
    {
        var uxml = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/SystemMessageWindow");
        Assert.IsNotNull(uxml);
        VisualElement root = uxml.Instantiate().Q("2Panels");
        Assert.IsNotNull(root);
        Assert.IsTrue(root.ClassListContains("il-native-sysmsg-dialog-root"));
        Assert.IsNotNull(root.Q<Label>("labelText"));
        Assert.IsNotNull(root.Q<Button>("OkButton"));
        Assert.IsNotNull(root.Q<Button>("CancelButton"));
    }

    [Test]
    public void Batch16_lineage2_game_shell_exposes_ui_containers()
    {
        var uxml = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/Lineage2_Game");
        Assert.IsNotNull(uxml);
        TemplateContainer tree = uxml.Instantiate();
        Assert.IsNotNull(tree.Q("UIContainer"));
        Assert.IsNotNull(tree.Q("UIContainerPopup"));
        Assert.IsNotNull(tree.Q("UIContainerTooltip"));
        Assert.IsNotNull(tree.Q("UIContainerSlot"));
        Assert.IsTrue(tree.Q("UIContainer").ClassListContains("il-native-lineage2-game-uicontainer"));
    }

    [Test]
    public void Batch16_uss_batch_marker_without_structural_pseudo_selectors()
    {
        string uss = File.ReadAllText(StyleSheetAssetPath);
        StringAssert.Contains("/* #3011 Batch 16:", uss);
        StringAssert.Contains(".il-native-sysmsg-dialog-root {", uss);
        StringAssert.Contains(".il-native-clan-change-title-content {", uss);
        StringAssert.Contains(".il-native-lineage2-game-uicontainer {", uss);
        StringAssert.DoesNotContain(":nth-child(", uss);
        StringAssert.DoesNotContain(":first-child", uss);
        StringAssert.DoesNotContain(":last-child", uss);
        StringAssert.DoesNotContain(":not(", uss);
    }
}