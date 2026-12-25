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

        MenuWindow.WireButtonTooltips(menu);

        Assert.AreEqual("Status (Alt+T)", menu.Q<Button>("CharacterButton").tooltip);
        Assert.AreEqual("Inventory (Alt+V)", menu.Q<Button>("InventoryButton").tooltip);
        Assert.AreEqual("Map (Alt+M)", menu.Q<Button>("MapButton").tooltip);
        Assert.AreEqual("System (Alt+X)", menu.Q<Button>("SystemMenuButton").tooltip);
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
        Assert.AreEqual(
            SystemMenuCatalog.WindowTitle,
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
