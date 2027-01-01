using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// #2994 / #3183: StatusWnd and layout-built HUD gauge captions use a crisp text-shadow halo (not UITK outline)
/// on 9–10px Tahoma so light bar fills stay readable without black blobbing on Unity 6000.x.
/// </summary>
public sealed class StatusWindowReadableText2994EditModeTests
{
    const string StyleSheetAssetPath = "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss";

    IPanel _panel;
    PanelSettings _panelSettings;

    [TearDown]
    public void TearDown()
    {
        if (_panelSettings != null)
            Object.DestroyImmediate(_panelSettings);
        _panel = null;
        _panelSettings = null;
    }

    [Test]
    public void Native_StatusWnd_labels_resolve_shadow_halo_not_outline_on_panel()
    {
        VisualElement root = InstantiateStatusWnd();
        AttachToPanel(root);

        AssertOutlineAndMetrics(root.Q<Label>("UserName"), 10f, Position.Relative);

        foreach (string name in new[] { "CPBar__text", "HPBar__text", "MPBar__text", "EXPBar__text" })
        {
            AssertOutlineAndMetrics(root.Q<Label>(name), 9f, Position.Absolute);
        }
    }

    [Test]
    public void Layout_built_TargetStatusWnd_gauge_label_resolves_shadow_not_outline_on_panel()
    {
        InterludeWindowLayout.ResetForEditModeTests();
        VisualElement host = new VisualElement();
        Assert.IsTrue(InterludeWindowLayout.Apply(host, "TargetStatusWnd"));
        Label hp = host.Q<Label>("barHP__text");
        Assert.IsNotNull(hp, "TargetStatusWnd barHP__text");
        AttachToPanel(host);

        AssertOutlineAndMetrics(hp, InterludeHudGaugeBarLabelStyle.RetailFontSizePx, hp.resolvedStyle.position);
    }

    static VisualElement InstantiateStatusWnd()
    {
        VisualTreeAsset uxml = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/StatusWindow");
        Assert.IsNotNull(uxml, "StatusWindow.uxml must load from Resources");
        VisualElement root = uxml.Instantiate().Q("StatusWnd");
        Assert.IsNotNull(root, "StatusWnd root element");
        root.style.width = 176f;
        root.style.height = 84f;
        InterludeHudGaugeBarLabelStyle.WireNativeStatusWndCaptionShadows(root);
        return root;
    }

    VisualElement AttachToPanel(VisualElement root)
    {
        if (_panel == null)
        {
            System.Type panelType = typeof(IPanel).Assembly.GetType("UnityEngine.UIElements.Panel");
            Assert.IsNotNull(panelType, "UI Toolkit Panel type not found");
            MethodInfo createEditorPanel = panelType.GetMethod(
                "CreateEditorPanel",
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.IsNotNull(createEditorPanel, "UI Toolkit Panel.CreateEditorPanel not found");
            _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            ThemeStyleSheet theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(
                "Assets/Resources/Unity/UI Toolkit/UnityDefaultRuntimeTheme.tss");
            Assert.IsNotNull(theme, "Unity default runtime theme");
            _panelSettings.themeStyleSheet = theme;
            _panel = (IPanel)createEditorPanel.Invoke(null, new object[] { _panelSettings });
            _panel.visualTree.style.width = 640;
            _panel.visualTree.style.height = 480;

            StyleSheet sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(StyleSheetAssetPath);
            Assert.IsNotNull(sheet, "L2StyleSheet.uss");
            if (!_panel.visualTree.styleSheets.Contains(sheet))
                _panel.visualTree.styleSheets.Add(sheet);
        }

        _panel.visualTree.Add(root);
        ForceLayout(root);
        return root;
    }

    void ForceLayout(VisualElement root)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        MethodInfo applyStyles = _panel.GetType().GetMethod("ApplyStyles", flags);
        MethodInfo validateLayout = _panel.GetType().GetMethod("ValidateLayout", flags);
        Assert.IsNotNull(applyStyles, "UI Toolkit panel ApplyStyles not found");
        Assert.IsNotNull(validateLayout, "UI Toolkit panel ValidateLayout not found");
        applyStyles.Invoke(_panel, null);
        validateLayout.Invoke(_panel, null);
        Assert.IsNotNull(root.panel, "root must be on a panel after attach");
    }

    static void AssertOutlineAndMetrics(Label label, float expectedFontSizePx, Position expectedPosition)
    {
        Assert.IsNotNull(label, "missing label");

        IResolvedStyle resolved = label.resolvedStyle;
        Assert.AreEqual(0f, resolved.unityTextOutlineWidth, 0.01f, label.name + " must not use UITK text outline");
        AssertRetailTextShadow(ResolvedTextShadow(label), label.name);
        Assert.AreEqual(expectedFontSizePx, resolved.fontSize, 0.01f, label.name + " font-size");
        Assert.AreEqual(expectedPosition, resolved.position, label.name + " position");
        Assert.AreEqual(0f, resolved.marginLeft, 0.01f, label.name + " margin-left");
        Assert.AreEqual(0f, resolved.marginTop, 0.01f, label.name + " margin-top");
        Assert.AreEqual(0f, resolved.paddingLeft, 0.01f, label.name + " padding-left");
        Assert.AreEqual(0f, resolved.letterSpacing, 0.01f, label.name + " letter-spacing");

        if (expectedPosition == Position.Absolute)
        {
            Assert.AreEqual(0f, label.resolvedStyle.left, 0.01f, label.name + " left");
            Assert.AreEqual(0f, label.resolvedStyle.top, 0.01f, label.name + " top");
            Assert.AreEqual(0f, label.resolvedStyle.right, 0.01f, label.name + " right");
            Assert.AreEqual(0f, label.resolvedStyle.bottom, 0.01f, label.name + " bottom");
        }
    }

    static TextShadow ResolvedTextShadow(VisualElement element)
    {
        if (element is Label label)
        {
            StyleKeyword keyword = label.style.textShadow.keyword;
            if (keyword != StyleKeyword.Null && keyword != StyleKeyword.Undefined)
                return label.style.textShadow.value;
        }

        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        PropertyInfo resolvedTextShadow = typeof(IResolvedStyle).GetProperty("textShadow", flags);
        if (resolvedTextShadow != null && element != null)
        {
            object fromResolved = resolvedTextShadow.GetValue(element.resolvedStyle);
            if (fromResolved is TextShadow shadow)
                return shadow;
        }

        MethodInfo getter = typeof(VisualElement).GetMethod("get_textShadow", flags);
        if (getter != null && getter.ReturnType == typeof(TextShadow))
            return (TextShadow)getter.Invoke(element, null);

        PropertyInfo textShadow = typeof(VisualElement).GetProperty("textShadow", flags);
        Assert.IsNotNull(
            textShadow,
            "UI Toolkit does not expose resolved text-shadow on this Unity version; cannot assert USS halo.");
        Assert.AreEqual(typeof(TextShadow), textShadow.PropertyType);
        return (TextShadow)textShadow.GetValue(element);
    }

    static void AssertRetailTextShadow(TextShadow shadow, string labelName)
    {
        Assert.AreEqual(
            InterludeHudGaugeBarLabelStyle.RetailTextShadowOffsetXPx,
            shadow.offset.x,
            0.05f,
            labelName + " text-shadow offset.x");
        Assert.AreEqual(
            InterludeHudGaugeBarLabelStyle.RetailTextShadowOffsetYPx,
            shadow.offset.y,
            0.05f,
            labelName + " text-shadow offset.y");
        Assert.AreEqual(
            InterludeHudGaugeBarLabelStyle.RetailTextShadowBlurRadiusPx,
            shadow.blurRadius,
            0.05f,
            labelName + " text-shadow blur");
        Color c = shadow.color;
        Assert.AreEqual(0f, c.r, 0.02f, labelName + " shadow color.r");
        Assert.AreEqual(0f, c.g, 0.02f, labelName + " shadow color.g");
        Assert.AreEqual(0f, c.b, 0.02f, labelName + " shadow color.b");
        Assert.AreEqual(
            InterludeHudGaugeBarLabelStyle.RetailTextShadowAlpha,
            c.a,
            0.05f,
            labelName + " text-shadow alpha");
    }
}