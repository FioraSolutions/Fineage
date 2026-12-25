using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Native StatusWindow.uxml contract: the elements StatusWindow binds exist with the expected types,
/// the four gauge fills are authored percentage fills, the shared 12 px left frame rail attaches,
/// only the root and the resize grip pick pointer input, and clicks on the grip / frame edges
/// do not target self (StatusWnd.uc OnLButtonDown).
/// </summary>
public sealed class StatusWindowNativeUxmlEditModeTests
{
    const string BindCorePath = "Assets/Scripts/UI/Game/StatusWindow.Bind.Core.cs";

    static VisualElement LoadStatusWnd()
    {
        VisualTreeAsset uxml = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/StatusWindow");
        Assert.IsNotNull(uxml, "StatusWindow.uxml must load from Resources");
        VisualElement root = uxml.Instantiate().Q("StatusWnd");
        Assert.IsNotNull(root, "StatusWnd root element");
        return root;
    }

    [Test]
    public void Native_StatusWnd_binds_all_fifteen_elements_with_expected_types()
    {
        VisualElement root = LoadStatusWnd();

        string[] labels =
        {
            "UserName",
            "StatusWnd_LevelTextBox",
            "CPBar__text",
            "HPBar__text",
            "MPBar__text",
            "EXPBar__text",
        };
        string[] elements =
        {
            "CPBar",
            "CPBar__fill",
            "HPBar",
            "HPBar__fill",
            "MPBar",
            "MPBar__fill",
            "EXPBar",
            "EXPBar__fill",
            "StatusWndRightTex",
        };
        Assert.AreEqual(15, labels.Length + elements.Length);

        foreach (string name in labels)
        {
            Assert.IsNotNull(root.Q<Label>(name), "StatusWindow.uxml must author Label '" + name + "'");
        }

        foreach (string name in elements)
        {
            VisualElement element = root.Q<VisualElement>(name);
            Assert.IsNotNull(element, "StatusWindow.uxml must author element '" + name + "'");
            Assert.IsNotInstanceOf<Label>(element, name + " is a bar / grip element, not a Label");
        }
    }

    [Test]
    public void Native_StatusWnd_gauge_fills_are_authored_percent_fills()
    {
        VisualElement root = LoadStatusWnd();
        foreach (string name in new[] { "CPBar__fill", "HPBar__fill", "MPBar__fill", "EXPBar__fill" })
        {
            VisualElement fill = root.Q(name);
            Assert.IsNotNull(fill, "missing fill " + name);
            Assert.IsTrue(fill.ClassListContains("l2-bar-percent-fill"),
                name + " must carry l2-bar-percent-fill so L2ResourceBarView sets a percentage width");
        }
    }

    [Test]
    public void Native_StatusWnd_paint_root_gutter_attaches_twelve_px_left_rail()
    {
        VisualElement root = LoadStatusWnd();
        // EditMode has no layout pass: give the host its xdat size (176x84) so the rail can measure its length,
        // the same way the MenuWnd rail test sizes its host.
        root.style.width = 176f;
        root.style.height = 84f;
        VisualElement rail = InterludeHudLeftFrameRail.PaintRootGutter(root, "StatusWnd");
        Assert.IsNotNull(rail, "PaintRootGutter must attach the shared left frame rail");
        Assert.AreSame(rail, root.Q(InterludeSmallWndLeftRail.ElementName));
        Assert.AreEqual(0f, rail.style.left.value.value, 0.01f);
        Assert.AreEqual(InterludeSmallWndLeftRail.StandardGutterWidthPx, rail.style.width.value.value, 0.01f);
        Assert.AreEqual(12f, rail.style.width.value.value, 0.01f);
    }

    [Test]
    public void Native_StatusWnd_only_root_and_resize_grip_pick_pointer_input()
    {
        VisualElement root = LoadStatusWnd();
        InterludeHudLeftFrameRail.PaintRootGutter(root, "StatusWnd");
        VisualElement grip = root.Q("StatusWndRightTex");
        Assert.IsNotNull(grip);

        Assert.AreEqual(PickingMode.Position, root.pickingMode, "StatusWnd root picks (drag / self-target click)");
        Assert.AreEqual(PickingMode.Position, grip.pickingMode, "StatusWndRightTex resize grip picks");

        var offenders = new List<string>();
        CollectPickableDescendants(root, offenders);
        Assert.IsEmpty(offenders,
            "Only the root and the resize grip may use PickingMode.Position; pickable children: " + string.Join(", ", offenders));
    }

    static void CollectPickableDescendants(VisualElement parent, List<string> offenders)
    {
        foreach (VisualElement child in parent.Children())
        {
            if (child.name != "StatusWndRightTex" && child.pickingMode != PickingMode.Ignore)
            {
                offenders.Add(string.IsNullOrEmpty(child.name) ? child.GetType().Name : child.name);
            }

            CollectPickableDescendants(child, offenders);
        }
    }

    [Test]
    public void Self_target_click_band_matches_original_StatusWnd_uc()
    {
        const float width = 176f;
        Assert.IsFalse(StatusWindow.IsSelfTargetClickX(0f, width), "left edge");
        Assert.IsFalse(StatusWindow.IsSelfTargetClickX(6f, width), "left frame rail");
        Assert.IsFalse(StatusWindow.IsSelfTargetClickX(13f, width), "X == rect.nX + 13 is excluded (strict >)");
        Assert.IsTrue(StatusWindow.IsSelfTargetClickX(13.5f, width));
        Assert.IsTrue(StatusWindow.IsSelfTargetClickX(88f, width), "window center");
        Assert.IsTrue(StatusWindow.IsSelfTargetClickX(165.5f, width));
        Assert.IsFalse(StatusWindow.IsSelfTargetClickX(166f, width), "X == right - 10 is excluded (strict <)");
        Assert.IsFalse(StatusWindow.IsSelfTargetClickX(172f, width), "right edge / resize grip");
        Assert.IsFalse(StatusWindow.IsSelfTargetClickX(300f, 310f), "right 10 px stay excluded after resize");
        Assert.IsTrue(StatusWindow.IsSelfTargetClickX(299f, 310f));
    }

    [Test]
    public void Resize_grip_click_stops_propagation_and_window_click_uses_edge_band()
    {
        string source = File.ReadAllText(BindCorePath);
        StringAssert.Contains("grip.RegisterCallback<ClickEvent>(evt => evt.StopPropagation());", source,
            "ClickEvent on the resize grip must not bubble to OnStatusWindowClicked");
        StringAssert.Contains("IsSelfTargetClickX(localX, _windowEle.layout.width)", source,
            "OnStatusWindowClicked must apply the original left 13 px / right 10 px exclusion");
    }
}
