using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// DragManipulator drag origin: legacy layout.x/y unless onDragStarted opts in (Refs #1841).
/// </summary>
public sealed class DragManipulatorDragOriginEditModeTests
{
    const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    IPanel _panel;
    PanelSettings _panelSettings;

    [TearDown]
    public void TearDown()
    {
        _panel?.visualTree?.Clear();
        if (_panelSettings != null)
            Object.DestroyImmediate(_panelSettings);
        _panel = null;
    }

    [Test]
    public void Without_onDragStarted_uses_layout_xy_not_world_bound_top_left()
    {
        EnsurePanel();
        var host = new VisualElement { name = "DragOriginHost" };
        host.style.width = 1280f;
        host.style.height = 720f;
        _panel.visualTree.Add(host);

        var root = new VisualElement { name = "PercentCentered" };
        root.style.position = Position.Absolute;
        root.style.width = 176f;
        root.style.height = 46f;
        root.style.left = Length.Percent(50f);
        root.style.top = 0f;
        root.style.translate = new Translate(new Length(-50f, LengthUnit.Percent), new Length(0f, LengthUnit.Pixel));
        host.Add(root);

        ForceLayout();

        float layoutX = root.layout.x;
        Vector2 visible = ParentTopLeft(root);
        Assert.That(
            (double)visible.x,
            Is.Not.EqualTo((double)layoutX).Within(0.5d),
            "precondition: percent+translate shifts visible x away from layout.x");

        var manipulator = new DragManipulator(root, root);
        root.AddManipulator(manipulator);

        SendPointerDown(root, root.worldBound.center);
        ForceLayout();

        Vector2 captured = StartPosition(manipulator);
        Assert.AreEqual((double)layoutX, (double)captured.x, 0.5d, "windows without onDragStarted keep legacy layout origin");
        Assert.AreEqual((double)root.layout.y, (double)captured.y, 0.5d);
        Assert.That(
            (double)captured.x,
            Is.Not.EqualTo((double)visible.x).Within(0.5d),
            "must not switch to world-bound origin without opt-in");
    }

    [Test]
    public void With_onDragStarted_uses_pixel_left_after_callback_materializes()
    {
        EnsurePanel();
        var host = new VisualElement { name = "DragOriginHost" };
        host.style.width = 1280f;
        host.style.height = 720f;
        _panel.visualTree.Add(host);

        var root = new VisualElement { name = "PercentCentered" };
        root.style.position = Position.Absolute;
        root.style.width = 176f;
        root.style.height = 46f;
        root.style.left = Length.Percent(50f);
        root.style.top = 0f;
        root.style.translate = new Translate(new Length(-50f, LengthUnit.Percent), new Length(0f, LengthUnit.Pixel));
        host.Add(root);

        ForceLayout();
        Vector2 visibleBefore = ParentTopLeft(root);
        float percentAnchorLayoutX = root.layout.x;
        Assert.That(
            (double)visibleBefore.x,
            Is.Not.EqualTo((double)percentAnchorLayoutX).Within(0.5d),
            "precondition: percent left anchors layout.x away from visible top-left");

        var manipulator = new DragManipulator(root, root, onDragStarted: () =>
        {
            root.style.right = StyleKeyword.Null;
            root.style.bottom = StyleKeyword.Null;
            root.style.left = visibleBefore.x;
            root.style.top = visibleBefore.y;
            root.style.translate = new Translate(new Length(0f, LengthUnit.Pixel), new Length(0f, LengthUnit.Pixel));
        });
        root.AddManipulator(manipulator);

        SendPointerDown(root, root.worldBound.center);
        ForceLayout();

        Vector2 captured = StartPosition(manipulator);
        Assert.AreEqual((double)visibleBefore.x, (double)captured.x, 0.5d);
        Assert.AreEqual((double)visibleBefore.y, (double)captured.y, 0.5d);
        Assert.That(
            (double)captured.x,
            Is.Not.EqualTo((double)percentAnchorLayoutX).Within(0.5d),
            "opt-in path must not use stale pre-drag layout.x");
    }

    void EnsurePanel()
    {
        if (_panel != null)
            return;
        System.Type panelType = typeof(IPanel).Assembly.GetType("UnityEngine.UIElements.Panel");
        MethodInfo createEditorPanel = panelType.GetMethod(
            "CreateEditorPanel",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
        ThemeStyleSheet theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(
            "Assets/Resources/Unity/UI Toolkit/UnityDefaultRuntimeTheme.tss");
        _panelSettings.themeStyleSheet = theme;
        _panel = (IPanel)createEditorPanel.Invoke(null, new object[] { _panelSettings });
    }

    void ForceLayout()
    {
        MethodInfo applyStyles = _panel.GetType().GetMethod("ApplyStyles", F);
        MethodInfo validateLayout = _panel.GetType().GetMethod("ValidateLayout", F);
        applyStyles.Invoke(_panel, null);
        validateLayout.Invoke(_panel, null);
    }

    static Vector2 ParentTopLeft(VisualElement ele)
    {
        VisualElement parent = ele.parent;
        Rect world = ele.worldBound;
        return parent.WorldToLocal(new Vector2(world.xMin, world.yMin));
    }

    static Vector2 StartPosition(DragManipulator manipulator) =>
        (Vector2)typeof(DragManipulator).GetField("_startPosition", F).GetValue(manipulator);

    static void SendPointerDown(VisualElement root, Vector2 panelPosition)
    {
        var down = new UnityEngine.Event { type = EventType.MouseDown, button = 0, mousePosition = panelPosition, clickCount = 1 };
        using (PointerDownEvent start = PointerDownEvent.GetPooled(down))
        {
            start.target = root;
            SendImmediate(root, start);
        }
    }

    static void SendImmediate(VisualElement target, EventBase evt)
    {
        MethodInfo send = null;
        foreach (MethodInfo mi in typeof(VisualElement).GetMethods(F))
        {
            ParameterInfo[] ps = mi.GetParameters();
            if (mi.Name == "SendEvent" && ps.Length == 2 && ps[0].ParameterType == typeof(EventBase))
                send = mi;
        }
        Assert.IsNotNull(send);
        System.Type modeType = send.GetParameters()[1].ParameterType;
        send.Invoke(target, new object[] { evt, System.Enum.Parse(modeType, "Immediate") });
    }
}