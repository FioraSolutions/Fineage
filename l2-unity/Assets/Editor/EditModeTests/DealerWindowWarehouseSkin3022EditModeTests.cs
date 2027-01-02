using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>#3022 playtest regressions: dealer ItemWindow chrome, scrollbars, transfer buttons, footer fit.</summary>
public sealed class DealerWindowWarehouseSkin3022EditModeTests
{
    const string UxmlPath = "Assets/Resources/Data/UI/_Elements/Game/Merchant/DealerWindow.uxml";
    const string StyleSheetResource = "Data/UI/_Elements/L2StyleSheet";

    static IPanel s_measurePanel;
    static PanelSettings s_measureOwner;

    [TearDown]
    public void TearDown() => DisposeMeasurePanel();

    [Test]
    public void Dealer_uses_DealerItemSlot_not_inventory_bag_slot_template()
    {
        string uiCs = File.ReadAllText(Path.Combine(
            Application.dataPath, "Scripts/UI/Game/Merchant/DealerWindow.Ui.cs"));
        StringAssert.Contains("L2InventoryUiAssets.DealerItemSlot", uiCs);
        StringAssert.DoesNotContain("L2InventoryUiAssets.InventoryBagSlot", uiCs);
    }

    [Test]
    public void Dealer_item_slot_uss_paints_ItemWindow_DF_not_transparent_bag_well()
    {
        string uss = File.ReadAllText("Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss");
        StringAssert.Contains(".il-native-dealer-slot-host .il-native-dealer-item-slot-bg", uss);
        string block = uss.Split(".il-native-dealer-slot-host .il-native-dealer-item-slot-bg")[1].Split('}')[0];
        StringAssert.Contains("ItemWindow_DF_SlotBox_Default", block);
        Assert.IsFalse(block.Contains("background-image: none"));
    }

    [Test]
    public void Dealer_scroll_views_use_il_native_l2_scroll_view()
    {
        TemplateContainer tree = BuildLaidOutDealerTree(out _);
        try
        {
            ScrollView top = tree.Q<ScrollView>("TopScroll");
            ScrollView bottom = tree.Q<ScrollView>("BottomScroll");
            Assert.IsNotNull(top);
            Assert.IsNotNull(bottom);
            Assert.IsTrue(top.ClassListContains(L2InterludeScrollView.BaseClass));
            Assert.IsTrue(bottom.ClassListContains(L2InterludeScrollView.BaseClass));
            Assert.IsTrue(top.ClassListContains(L2InterludeScrollView.RightColumnClass));
        }
        finally
        {
            TearDownMeasureHost(tree);
        }
    }

    [Test]
    public void Dealer_has_Up_and_Down_transfer_buttons_between_item_windows()
    {
        string uxml = File.ReadAllText(UxmlPath);
        StringAssert.Contains("name=\"UpButton\"", uxml);
        StringAssert.Contains("name=\"DownButton\"", uxml);
        TemplateContainer tree = BuildLaidOutDealerTree(out VisualElement root);
        try
        {
            Assert.IsNotNull(root.Q("UpButton"));
            Assert.IsNotNull(root.Q("DownButton"));
        }
        finally
        {
            TearDownMeasureHost(tree);
        }
    }

    [Test]
    public void Dealer_ok_cancel_buttons_fit_inside_back_plate()
    {
        TemplateContainer tree = BuildLaidOutDealerTree(out VisualElement root);
        try
        {
            VisualElement back = root.Q("BackTexture");
            Button ok = root.Q<Button>("SuccessButton");
            Button cancel = root.Q<Button>("CloseButton");
            Assert.IsNotNull(back);
            Assert.IsNotNull(ok);
            Assert.IsNotNull(cancel);
            ForceLayout(tree);

            float backHeight = back.resolvedStyle.height;
            Assert.LessOrEqual(ok.worldBound.yMax, back.worldBound.yMax + 0.5f,
                "OK must not clip below Store1_back");
            Assert.LessOrEqual(cancel.worldBound.yMax, back.worldBound.yMax + 0.5f,
                "Cancel must not clip below Store1_back");
            Assert.Greater(backHeight, 350f);
        }
        finally
        {
            TearDownMeasureHost(tree);
        }
    }

    static TemplateContainer BuildLaidOutDealerTree(out VisualElement root)
    {
        StyleSheet sheet = Resources.Load<StyleSheet>(StyleSheetResource);
        VisualTreeAsset uxml = Resources.Load<VisualTreeAsset>(DealerWindowCatalog.UxmlResource);
        TemplateContainer tree = uxml.Instantiate();
        root = tree.Q("DealerWnd");
        root.AddToClassList(DealerWindowCatalog.NativeWindowClass);
        tree.styleSheets.Add(sheet);

        ScrollView top = root.Q<ScrollView>("TopScroll");
        ScrollView bottom = root.Q<ScrollView>("BottomScroll");
        L2InterludeScrollView.ApplyRightColumn(top);
        L2InterludeScrollView.ApplyRightColumn(bottom);

        DisposeMeasurePanel();
        System.Type panelType = typeof(IPanel).Assembly.GetType("UnityEngine.UIElements.Panel");
        MethodInfo createEditorPanel = panelType.GetMethod(
            "CreateEditorPanel",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        s_measureOwner = ScriptableObject.CreateInstance<PanelSettings>();
        s_measurePanel = (IPanel)createEditorPanel.Invoke(null, new object[] { s_measureOwner });
        VisualElement panelRoot = s_measurePanel.visualTree;
        panelRoot.style.width = 640;
        panelRoot.style.height = 720;
        panelRoot.styleSheets.Add(sheet);
        panelRoot.Add(tree);
        ForceLayout(tree);
        return tree;
    }

    static void TearDownMeasureHost(TemplateContainer tree)
    {
        tree?.RemoveFromHierarchy();
        DisposeMeasurePanel();
    }

    static void DisposeMeasurePanel()
    {
        (s_measurePanel as System.IDisposable)?.Dispose();
        s_measurePanel = null;
        if (s_measureOwner != null)
        {
            Object.DestroyImmediate(s_measureOwner);
            s_measureOwner = null;
        }
    }

    static void ForceLayout(VisualElement root)
    {
        IPanel panel = root.panel;
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        panel.GetType().GetMethod("ApplyStyles", flags)?.Invoke(panel, null);
        panel.GetType().GetMethod("ValidateLayout", flags)?.Invoke(panel, null);
    }
}