using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>#3022: native Shop/Warehouse dealer chrome (il-native-dealer-*), sysstring titles, non-overlapping footer.</summary>
public sealed class DealerWindowNativeLayout3022EditModeTests
{
    const string UxmlPath = "Assets/Resources/Data/UI/_Elements/Game/Merchant/DealerWindow.uxml";
    const string EnSysstringPath = "Assets/StreamingAssets/Data/Meta/sysstring-e.tsv";
    const string StyleSheetResource = "Data/UI/_Elements/L2StyleSheet";

    static IPanel s_measurePanel;
    static PanelSettings s_measureOwner;

    [TearDown]
    public void TearDown() => DisposeMeasurePanel();

    static VisualElement LoadDealerRoot()
    {
        var uxml = Resources.Load<VisualTreeAsset>(DealerWindowCatalog.UxmlResource);
        Assert.IsNotNull(uxml);
        TemplateContainer tree = uxml.Instantiate();
        VisualElement root = tree.Q("DealerWnd");
        Assert.IsNotNull(root, "DealerWnd root");
        return root;
    }

    [Test]
    public void Native_dealer_root_uses_il_native_dealer_window_and_not_window_template()
    {
        string text = File.ReadAllText(UxmlPath);
        Assert.IsFalse(text.Contains("WindowTemplate"), "DealerWindow must not use WindowTemplate");
        Assert.IsFalse(text.Contains("<ui:Instance"), "DealerWindow must not instance templates");
        Assert.IsFalse(text.Contains("style=\""), "DealerWindow.uxml must not use inline styles");

        VisualElement root = LoadDealerRoot();
        Assert.IsTrue(root.ClassListContains(DealerWindowCatalog.NativeWindowClass));
    }

    [Test]
    public void Native_dealer_footer_weight_and_price_column_do_not_overlap()
    {
        VisualElement root = LoadDealerRoot();
        Assert.IsNotNull(root.Q("InvenWeightRow"));
        Assert.IsNotNull(root.Q("PriceColumn"));

        float weightRight = DealerWindowCatalog.FooterWeightLeft + DealerWindowCatalog.FooterWeightWidth;
        Assert.Less(weightRight, DealerWindowCatalog.FooterPriceValueLeft,
            "xdat InvenWeight (28+70) must stay left of PriceText (x=158)");
    }

    [Test]
    public void Warehouse_title_uses_sysstring_1216_english()
    {
        BindRuntimeSysstringsFrom(EnSysstringPath);
        Assert.IsTrue(
            DealerWindow.TryGetSysstring(DealerWindowCatalog.SysstringPrivateWarehouseTitle, out string en));
        StringAssert.Contains("Private Warehouse", en);
    }

    [Test]
    public void Warehouse_title_sysstring_1216_russian_from_localized_table()
    {
        string ruPath = Path.Combine(Application.temporaryCachePath, "sysstring-r-3022-test.tsv");
        File.WriteAllText(ruPath, "1216\tЧастный склад\n");
        BindRuntimeSysstringsFrom(ruPath);
        Assert.IsTrue(
            DealerWindow.TryGetSysstring(DealerWindowCatalog.SysstringPrivateWarehouseTitle, out string ru));
        StringAssert.Contains("Частный склад", ru);
    }

    [Test]
    public void Price_and_adena_values_accept_long_item_names_and_large_amounts_without_clipping_into_weight()
    {
        TemplateContainer tree = BuildLaidOutDealerTree(out VisualElement root);
        try
        {
            Label price = root.Q<Label>("PriceText");
            Label adena = root.Q<Label>("AdenaText");
            Label weightText = root.Q<Label>("InvenWeight__text");
            VisualElement weightRow = root.Q("InvenWeightRow");
            VisualElement priceColumn = root.Q("PriceColumn");
            price.text = new string('W', 40);
            adena.text = "999,999,999,999";
            weightText.text = "14%";
            ForceLayout(tree);

            Assert.AreEqual(89f, price.resolvedStyle.width, 1f);
            Assert.LessOrEqual(price.resolvedStyle.width, 92f);
            Assert.IsFalse(RectsOverlap(weightRow.worldBound, priceColumn.worldBound),
                "InvenWeight row must stay left of Price column after layout");
            Rect weightBar = root.Q("InvenWeight").worldBound;
            Rect weightLabel = weightText.worldBound;
            Assert.GreaterOrEqual(weightLabel.xMin, weightBar.xMin - 0.5f);
            Assert.LessOrEqual(weightLabel.xMax, weightBar.xMax + 0.5f,
                "weight percent label must stay inside the weight bar, not over Price");
        }
        finally
        {
            TearDownMeasureHost(tree);
        }
    }

    [Test]
    public void Warehouse_title_bar_does_not_paint_adena_suffix_and_leaves_room_for_chrome_buttons()
    {
        string interludeStringsPath = Path.Combine(
            Application.dataPath,
            "Scripts/UI/Game/Merchant/DealerWindow.InterludeStrings.cs");
        string interludeSource = File.ReadAllText(interludeStringsPath);
        StringAssert.Contains("SetRuntimeWindowTitle", interludeSource);
        int titleMethod = interludeSource.IndexOf("void ApplyWindowTitleSysstring", System.StringComparison.Ordinal);
        Assert.GreaterOrEqual(titleMethod, 0);
        int nextMethod = interludeSource.IndexOf("\n    void ", titleMethod + 1, System.StringComparison.Ordinal);
        string titleMethodBody = nextMethod > titleMethod
            ? interludeSource.Substring(titleMethod, nextMethod - titleMethod)
            : interludeSource.Substring(titleMethod);
        Assert.IsFalse(titleMethodBody.Contains("adena"),
            "warehouse window title must be sysstring-only; adena belongs in the footer");

        TemplateContainer tree = BuildLaidOutDealerTree(out VisualElement root);
        try
        {
            root.style.width = DealerWindowCatalog.WindowWidth;
            root.style.height = DealerWindowCatalog.WindowHeight;
            VisualElement titleBar = InterludeWindowTitleChrome.EnsureTitleBar(
                root,
                string.Empty,
                absolutePositioned: false);
            Assert.IsNotNull(titleBar);
            Label titleLabel = titleBar.Q<Label>(InterludeWindowTitleChrome.TitleLabelName);
            VisualElement headerButtons = titleBar.Q("HeaderButtons");
            Assert.IsNotNull(titleLabel);
            Assert.IsNotNull(headerButtons);

            const string longRetailStyleTitle = "Private Warehouse (30 adena)";
            InterludeWindowTitleChrome.SetRuntimeWindowTitle(root, longRetailStyleTitle);
            ForceLayout(tree);

            Rect titleRect = titleLabel.worldBound;
            Rect buttonsRect = headerButtons.worldBound;
            Assert.Less(titleRect.xMax, buttonsRect.xMin + 2f,
                "title label flex area must end before minimize/close buttons");
        }
        finally
        {
            TearDownMeasureHost(tree);
        }
    }

    [Test]
    public void Warehouse_deposit_and_withdraw_panels_use_PriceSell_and_PriceBuy_slots()
    {
        string lifecyclePath = Path.Combine(
            Application.dataPath,
            "Scripts/UI/Game/Merchant/Support/ShopInventoryController.Lifecycle.Core.cs");
        string source = File.ReadAllText(lifecyclePath);
        StringAssert.Contains("SlotType.PriceSell", source);
        StringAssert.Contains("SlotType.PriceBuy", source);

        string warehousePath = Path.Combine(
            Application.dataPath,
            "Scripts/Networking/Net/Domain/NetNpcWindows.Warehouse.cs");
        string warehouseSource = File.ReadAllText(warehousePath);
        StringAssert.Contains("ProductType.WHDepositList", warehouseSource);
        StringAssert.Contains("ProductType.WHWithdrawList", warehouseSource);
        StringAssert.Contains("WarehouseTitleSysstring", warehouseSource);
    }

    static void BindRuntimeSysstringsFrom(string absolutePath)
    {
        var table = new SysStringTable();
        var dict = new Dictionary<int, SysStringData>();
        if (File.Exists(absolutePath))
        {
            foreach (string line in File.ReadLines(absolutePath))
            {
                int tab = line.IndexOf('\t');
                if (tab <= 0 || !int.TryParse(line.Substring(0, tab), out int id))
                    continue;
                string text = line.Substring(tab + 1);
                dict[id] = new SysStringData { Id = id, Name = DatUtils.CleanupString(text) };
            }
        }

        FieldInfo stringsField =
            typeof(SysStringTable).GetField("_strings", BindingFlags.NonPublic | BindingFlags.Instance);
        stringsField?.SetValue(table, dict);
        TablePacketServices.Bind(sysStrings: table);
    }

    static TemplateContainer BuildLaidOutDealerTree(out VisualElement root)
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