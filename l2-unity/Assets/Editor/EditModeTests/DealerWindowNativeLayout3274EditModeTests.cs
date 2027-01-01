using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>#3274: ShopWnd dealer grid (32×32 ItemWindow pitch), opaque plate, non-overlapping Adena vs OK/Cancel.</summary>
public sealed class DealerWindowNativeLayout3274EditModeTests
{
    const string StyleSheetResource = "Data/UI/_Elements/L2StyleSheet";

    static IPanel s_measurePanel;
    static PanelSettings s_measureOwner;

    [TearDown]
    public void TearDown() => DisposeMeasurePanel();

    [Test]
    public void Dealer_sale_grid_slots_are_32px_with_six_columns_in_239px_host()
    {
        TemplateContainer tree = BuildLaidOutDealerTree(out VisualElement sellHost, out VisualElement root);
        try
        {
            VisualTreeAsset slotTemplate = Resources.Load<VisualTreeAsset>(L2InventoryUiAssets.InventoryBagSlot);
            Assert.IsNotNull(slotTemplate);
            for (int i = 0; i < 12; i++)
                L2SlotGridLayout.InstantiateSlot(slotTemplate, sellHost);

            ForceLayout(tree);

            List<VisualElement> slots = sellHost.Query(className: "il-native-inventory-bag-slot").ToList();
            Assert.AreEqual(12, slots.Count);
            foreach (VisualElement slot in slots)
            {
                Assert.AreEqual(DealerWindowCatalog.ItemIconSize, slot.resolvedStyle.width, 0.51f, "slot width");
                Assert.AreEqual(DealerWindowCatalog.ItemIconSize, slot.resolvedStyle.height, 0.51f, "slot height");
                Assert.AreEqual(Overflow.Hidden, slot.resolvedStyle.overflow, slot.name + " overflow");
            }

            Rect row0 = slots[0].worldBound;
            Rect row5 = slots[5].worldBound;
            Rect row6 = slots[6].worldBound;
            Assert.Less(row5.xMax, row0.xMin + DealerWindowCatalog.ItemWindowWidth + 0.5f,
                "sixth column must stay inside the 239px ItemWindow width");
            Assert.Greater(row6.yMin, row0.yMax - 0.5f, "row 1 must sit below row 0");
        }
        finally
        {
            TearDownMeasureHost(tree);
        }
    }

    [Test]
    public void Dealer_back_plate_is_opaque_under_store_art()
    {
        TemplateContainer tree = BuildLaidOutDealerTree(out _, out VisualElement root);
        try
        {
            VisualElement window = root;
            VisualElement back = root.Q("BackTexture");
            Assert.IsNotNull(window);
            Assert.IsNotNull(back);
            ForceLayout(tree);
            Assert.Greater(window.resolvedStyle.backgroundColor.a, 0.99f, "window root background alpha");
            Assert.Greater(back.resolvedStyle.backgroundColor.a, 0.99f, "Store1_back underlay alpha");
        }
        finally
        {
            TearDownMeasureHost(tree);
        }
    }

    [Test]
    public void Dealer_adena_row_does_not_overlap_ok_cancel_buttons()
    {
        TemplateContainer tree = BuildLaidOutDealerTree(out _, out VisualElement root);
        try
        {
            Label adena = root.Q<Label>("AdenaText");
            Button ok = root.Q<Button>("SuccessButton");
            Button cancel = root.Q<Button>("CloseButton");
            Assert.IsNotNull(adena);
            Assert.IsNotNull(ok);
            Assert.IsNotNull(cancel);
            ForceLayout(tree);

            Rect adenaRect = adena.worldBound;
            Rect okRect = ok.worldBound;
            Rect cancelRect = cancel.worldBound;
            Assert.IsFalse(RectsOverlap(adenaRect, okRect), "AdenaText vs OK");
            Assert.IsFalse(RectsOverlap(adenaRect, cancelRect), "AdenaText vs Cancel");
            Assert.LessOrEqual(adenaRect.yMax, okRect.yMin + 0.5f, "Adena must sit above the button row");
        }
        finally
        {
            TearDownMeasureHost(tree);
        }
    }

    static TemplateContainer BuildLaidOutDealerTree(out VisualElement sellHost, out VisualElement root)
    {
        StyleSheet sheet = Resources.Load<StyleSheet>(StyleSheetResource);
        Assert.IsNotNull(sheet);
        VisualTreeAsset uxml = Resources.Load<VisualTreeAsset>(DealerWindowCatalog.UxmlResource);
        Assert.IsNotNull(uxml);
        TemplateContainer tree = uxml.Instantiate();
        root = tree.Q("DealerWnd");
        Assert.IsNotNull(root);
        root.AddToClassList(DealerWindowCatalog.NativeWindowClass);
        tree.styleSheets.Add(sheet);

        sellHost = root.Q(className: "content-sell");
        Assert.IsNotNull(sellHost);

        DisposeMeasurePanel();
        System.Type panelType = typeof(IPanel).Assembly.GetType("UnityEngine.UIElements.Panel");
        Assert.IsNotNull(panelType);
        MethodInfo createEditorPanel = panelType.GetMethod(
            "CreateEditorPanel",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.IsNotNull(createEditorPanel);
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
        Assert.IsNotNull(panel, "element must be attached to a panel for layout");
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        MethodInfo applyStyles = panel.GetType().GetMethod("ApplyStyles", flags);
        MethodInfo validateLayout = panel.GetType().GetMethod("ValidateLayout", flags);
        Assert.IsNotNull(applyStyles);
        Assert.IsNotNull(validateLayout);
        applyStyles.Invoke(panel, null);
        validateLayout.Invoke(panel, null);
    }

    static bool RectsOverlap(Rect a, Rect b, float tolerance = 0.5f) =>
        a.xMax > b.xMin + tolerance
        && b.xMax > a.xMin + tolerance
        && a.yMax > b.yMin + tolerance
        && b.yMax > a.yMin + tolerance;
}