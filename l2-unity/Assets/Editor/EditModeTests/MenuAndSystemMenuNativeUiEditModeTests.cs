using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Runtime UI Toolkit EditMode tests for native MenuWnd tooltips and SystemMenuWindow
/// titlebar, minimize-to-icon/restore, non-drifting open/close, and row clicks.
/// </summary>
public sealed class MenuAndSystemMenuNativeUiEditModeTests
{
    GameObject _go;

    [TearDown]
    public void TearDown()
    {
        if (_go != null)
            Object.DestroyImmediate(_go);
    }

    [Test]
    public void MenuWnd_tooltips_match_all_four_interlude_keybindings()
    {
        VisualTreeAsset uxml = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/MenuWindow");
        Assert.IsNotNull(uxml, "MenuWindow.uxml must load");

        VisualElement tree = uxml.Instantiate();
        VisualElement menu = tree.Q("MenuWindow");
        Assert.IsNotNull(menu, "MenuWindow root");

        FineageLocalization.EnsureLoaded();
        MenuWindow.WireButtonTooltips(menu);

        Assert.AreEqual(L10n.Get("ui.menu.tooltip.character"), menu.Q<Button>("CharacterButton").tooltip);
        Assert.AreEqual(L10n.Get("ui.menu.tooltip.inventory"), menu.Q<Button>("InventoryButton").tooltip);
        Assert.AreEqual(L10n.Get("ui.menu.tooltip.map"), menu.Q<Button>("MapButton").tooltip);
        Assert.AreEqual(L10n.Get("ui.menu.tooltip.system"), menu.Q<Button>("SystemMenuButton").tooltip);

        PlayerLanguage.SetTag("ru");
        MenuWindow.WireButtonTooltips(menu);
        Assert.AreEqual(L10n.Get("ui.menu.tooltip.character"), menu.Q<Button>("CharacterButton").tooltip);
    }

    [Test]
    public void SystemMenuWindow_titlebar_minimize_restore_and_no_position_drift()
    {
        SystemMenuWindow wnd = CreateInitializedSystemMenuWindow(out VisualElement root, out VisualElement windowEle);

        // Shared titlebar: Close-Window-Button + Minimize-Window-Button, no legacy CloseButton.
        VisualElement titleBar = windowEle.Q(InterludeWindowTitleChrome.TitleBarName);
        Assert.IsNotNull(titleBar, "Shared InterludeTitleBar must be attached");
        Assert.IsNotNull(titleBar.Q<Button>(InterludeWindowTitleChrome.CloseButtonName), "Close-Window-Button");
        Assert.IsNotNull(titleBar.Q<Button>(InterludeWindowTitleChrome.MinimizeButtonName), "Minimize-Window-Button");
        Assert.IsNull(windowEle.Q("CloseButton"), "Legacy CloseButton must not exist");
        FineageLocalization.EnsureLoaded();
        Assert.AreEqual(
            L10n.Get(SystemMenuCatalog.WindowTitleKey),
            titleBar.Q<Label>(InterludeWindowTitleChrome.TitleLabelName).text);

        // Show window, then close via HideWindow (X): NOT minimized.
        wnd.ShowWindow();
        Assert.IsTrue(wnd.IsWindowVisible, "Visible after ShowWindow");
        Assert.IsFalse(wnd.IsMinimized, "Not minimized when visible");

        wnd.HideWindow();
        Assert.IsFalse(wnd.IsWindowVisible, "Hidden after HideWindow (X)");
        Assert.IsFalse(wnd.IsMinimized, "Close (X) must not show minimized icon");

        // Show again, then minimize (-): window hides AND minimized icon appears.
        wnd.ShowWindow();
        wnd.MinimizeToIcon();
        Assert.IsFalse(wnd.IsWindowVisible, "Window hides on minimize");
        Assert.IsTrue(wnd.IsMinimized, "Minimize (-) must show minimized icon");
        Assert.IsNotNull(wnd.MinimizedIconElement, "MinimizedIconElement must exist");
        Assert.AreEqual(DisplayStyle.Flex, wnd.MinimizedIconElement.style.display.value);
        Assert.AreSame(root, wnd.MinimizedIconElement.parent, "Minimized icon attached to root");

        // Clicking / restoring from minimized icon hides icon and shows window.
        wnd.RestoreFromMinimizedIcon();
        Assert.IsTrue(wnd.IsWindowVisible, "Restored window must be visible");
        Assert.IsFalse(wnd.IsMinimized, "Minimized icon must hide on restore");
        Assert.AreEqual(DisplayStyle.None, wnd.MinimizedIconElement.style.display.value);

        // Repeated ToggleHideWindow cycles must NEVER drift transform.position.
        Vector3 initialPos = windowEle.transform.position;
        for (int i = 0; i < 10; i++)
        {
            wnd.ToggleHideWindow();
            Assert.AreEqual(initialPos, windowEle.transform.position, "No position drift at toggle " + i);
        }
    }

    [Test]
    public void SystemMenuWindow_row_click_hides_popup()
    {
        SystemMenuWindow wnd = CreateInitializedSystemMenuWindow(out _, out _);
        wnd.ShowWindow();
        Assert.IsTrue(wnd.IsWindowVisible);

        wnd.InvokeRowClickForTest(SystemMenuItemId.Community);
        Assert.IsFalse(wnd.IsWindowVisible, "Row click must hide SystemMenuWindow");
    }

    [Test]
    public void Escape_closes_open_SystemMenuWindow_before_clearing_selected_target()
    {
        SystemMenuWindow wnd = CreateInitializedSystemMenuWindow(out _, out VisualElement windowEle);

        GameObject uiGo = new GameObject("L2GameUIEscTest");
        GameObject targetGo = new GameObject("EscSelectedTarget");
        GameObject tmGo = new GameObject("EscTargetManager");
        try
        {
            L2GameUI ui = uiGo.AddComponent<L2GameUI>();
            // EditMode AddComponent does not run Awake, so _openedWindows stays null.
            MethodInfo awake = typeof(L2GameUI).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(awake, "L2GameUI.Awake");
            awake.Invoke(ui, null);
            SystemUIPacketServices.Bind(ui: ui);

            TargetManager targets = tmGo.AddComponent<TargetManager>();
            TargetData selected = new TargetData(new ObjectData(targetGo));
            SetField(targets, "_target", selected);
            ControllerPacketServices.Bind(targets: targets);
            Assert.IsTrue(targets.HasTarget(), "Fixture must start with a selected target");

            wnd.ShowWindow();
            Assert.IsTrue(wnd.IsWindowVisible, "SystemMenuWindow open before Esc");

            var opened = typeof(L2GameUI).GetField("_openedWindows", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(opened, "_openedWindows field");
            var list = opened.GetValue(ui) as System.Collections.IList;
            Assert.IsNotNull(list, "_openedWindows list");
            Assert.IsTrue(list.Contains(wnd), "ShowWindow must register SystemMenuWindow in _openedWindows");

            MethodInfo escape = typeof(L2GameUI).GetMethod("OnEscape", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(escape, "OnEscape");
            escape.Invoke(ui, null);

            Assert.IsFalse(wnd.IsWindowVisible, "Esc must close the open SystemMenuWindow");
            Assert.IsTrue(targets.HasTarget(), "Esc must not clear the selected target while SystemMenuWindow is open");
            Assert.IsFalse(list.Contains(wnd), "HideWindow must unregister SystemMenuWindow from _openedWindows");

            VisualElement overlay = windowEle.Q("InterludeOuterBorderOverlay");
            Assert.IsNotNull(overlay, "Outer border must be an overlay, not a border on the window host");
            Assert.AreEqual(PickingMode.Ignore, overlay.pickingMode);
            Assert.AreEqual(Position.Absolute, overlay.style.position.value);
            Assert.AreEqual(0f, windowEle.style.borderLeftWidth.value, "Host border would shrink the 172x295 content box");
        }
        finally
        {
            Object.DestroyImmediate(uiGo);
            Object.DestroyImmediate(targetGo);
            Object.DestroyImmediate(tmGo);
        }
    }

    SystemMenuWindow CreateInitializedSystemMenuWindow(out VisualElement root, out VisualElement windowEle)
    {
        VisualTreeAsset uxml = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/SystemMenuWindow");
        Assert.IsNotNull(uxml, "SystemMenuWindow.uxml must load");

        root = new VisualElement { name = "TestRoot" };
        VisualElement inst = uxml.Instantiate();
        windowEle = inst.Q("SystemMenuWindow");
        Assert.IsNotNull(windowEle, "SystemMenuWindow root element");
        root.Add(windowEle);

        _go = new GameObject("SystemMenuWindowTestHost");
        SystemMenuWindow wnd = _go.AddComponent<SystemMenuWindow>();

        SetField(wnd, "_root", root);
        SetField(wnd, "_windowEle", windowEle);
        SetField(wnd, "_isWindowHidden", true);

        wnd.InitializeNativeChromeAndRows();
        wnd.HideWindow();
        return wnd;
    }

    static void SetField(object target, string fieldName, object value)
    {
        System.Type t = target.GetType();
        while (t != null)
        {
            FieldInfo fi = t.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (fi != null)
            {
                fi.SetValue(target, value);
                return;
            }
            t = t.BaseType;
        }
        Assert.Fail("Could not find field '" + fieldName + "' on " + target.GetType().Name);
    }
}
