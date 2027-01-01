using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>#3011 Batch 13: DeadWindow, DialogBox, drag/inventory fragments, SystemMessage dropdown USS/UXML.</summary>
public sealed class HudUtilityNativeUxml3011EditModeTests
{
    const string StyleSheetAssetPath = "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss";

    static void AssertNoInlineStyles(string uxmlPath)
    {
        string text = File.ReadAllText(uxmlPath);
        Assert.IsFalse(text.Contains("style=\""), uxmlPath + " must not use inline style attributes");
    }

    [Test]
    public void Native_Dead_uxml_has_no_inline_styles()
    {
        const string path = "Assets/Resources/Data/UI/_Elements/Game/DeadWindow.uxml";
        AssertNoInlineStyles(path);
        StringAssert.DoesNotContain("WindowTemplate", File.ReadAllText(path));

        var uxml = Resources.Load<VisualTreeAsset>(DeadWindowCatalog.UxmlResource);
        Assert.IsNotNull(uxml);
        TemplateContainer tree = uxml.Instantiate();
        VisualElement root = tree.Q("All");
        Assert.IsNotNull(root);
        Assert.IsTrue(root.ClassListContains(DeadWindowCatalog.NativeRootClass));
        Assert.IsNotNull(root.Q<Button>("VillageButton"));
        Assert.IsNotNull(root.Q<Button>("FixedButton"));
    }

    [Test]
    public void Native_DialogBox_uxml_has_no_inline_styles()
    {
        const string path = "Assets/Resources/Data/UI/_Elements/Game/DialogBox.uxml";
        AssertNoInlineStyles(path);
        StringAssert.Contains("il-native-ui-hidden", File.ReadAllText(path));
    }

    [Test]
    public void Native_Inventory_fragments_have_no_inline_styles()
    {
        AssertNoInlineStyles("Assets/Resources/Data/UI/_Elements/Game/Inventory/InventoryMin.uxml");
        AssertNoInlineStyles("Assets/Resources/Data/UI/_Elements/Game/Inventory/IconOverlay.uxml");
        AssertNoInlineStyles("Assets/Resources/Data/UI/_Elements/Game/Inventory/InventoryTab.uxml");
        AssertNoInlineStyles("Assets/Resources/Data/UI/_Elements/Game/Inventory/InventoryTabHeader.uxml");

        VisualTreeAsset tab = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/Inventory/InventoryTab");
        VisualElement tabPage = tab.Instantiate().Q("Tab");
        Assert.IsTrue(tabPage.ClassListContains("il-native-inventory-tab-page"));
        Assert.IsNotNull(tabPage.Q("Content"));

        VisualTreeAsset header = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/Inventory/InventoryTabHeader");
        VisualElement tabHeader = header.Instantiate().Q(className: "tab-header");
        Assert.IsNotNull(tabHeader);
        Assert.IsTrue(tabHeader.ClassListContains("il-native-inventory-tab-header"));
    }

    [Test]
    public void Native_DragIcon_uxml_has_no_inline_styles()
    {
        AssertNoInlineStyles("Assets/Resources/Data/UI/_Elements/Game/DragAndDrop/DragIcon.uxml");
        VisualElement iconHost = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/DragAndDrop/DragIcon")
            .Instantiate()
            .Q(className: "il-native-drag-content");
        Assert.IsNotNull(iconHost.Q("Icon"));
    }

    [Test]
    public void Native_Sysmsg_dropdown_uxml_has_no_inline_styles_and_keeps_controls()
    {
        const string path = "Assets/Resources/Data/UI/_Elements/Game/SystemMessageDropBoxWidow.uxml";
        AssertNoInlineStyles(path);

        VisualTreeAsset uxml = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/SystemMessageDropBoxWidow");
        Assert.IsNotNull(uxml);
        TemplateContainer tree = uxml.Instantiate();
        VisualElement root = tree.Q("SystemMessageComboBox");
        Assert.IsNotNull(root);
        Assert.IsTrue(root.ClassListContains("il-native-sysmsg-dropdown-root"));
        Assert.IsNotNull(root.Q<Label>("labelText"));
        Assert.IsNotNull(root.Q<DropdownField>("comboBox"));
        Assert.IsNotNull(root.Q<Button>("OkButton"));
        Assert.IsNotNull(root.Q<Button>("CancelButton"));
    }

    [Test]
    public void Native_Hud_utility_uss_declares_batch_classes()
    {
        string uss = File.ReadAllText(StyleSheetAssetPath);
        StringAssert.Contains(".il-native-dead-root {", uss);
        StringAssert.Contains(".il-native-drag-content {", uss);
        StringAssert.Contains(".il-native-inventory-tab-page {", uss);
        StringAssert.Contains(".il-native-sysmsg-dropdown-root {", uss);
        StringAssert.Contains(".il-native-ui-hidden {", uss);
        StringAssert.DoesNotContain(":nth-child(", uss);
    }
}