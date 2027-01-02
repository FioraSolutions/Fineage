using System;
using System.Collections;
using UnityEngine.UIElements;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using VContainer;

public partial class StatusWindow
{
    /// <summary>interface.xdat StatusWnd size (docs/ui-original/StatusWnd.json): 176x84, the minimum resize width.</summary>
    const float InterludeStatusWndWidth = 176f;

    protected override IEnumerator BuildWindow(VisualElement root) {
        InitWindow(root);
        if (_windowEle == null)
        {
            Debug.LogError("[StatusWindow] StatusWindow.uxml did not instantiate — the player status HUD is missing.");
            yield break;
        }

        yield return new WaitForEndOfFrame();

        // Left 12px column: the shared native SmallWnd frame rail (same chrome MenuWnd uses).
        VisualElement rail = InterludeHudLeftFrameRail.PaintRootGutter(_windowEle, "StatusWnd");
        if (rail == null)
        {
            Debug.LogError("[StatusWindow] Failed to attach shared left frame rail (InterludeSmallWndLeftRail).");
        }

        DragManipulator drag = new DragManipulator(_windowEle, _windowEle);
        _windowEle.AddManipulator(drag);

        _windowEle.RegisterCallback<ClickEvent>(OnStatusWindowClicked);

        _nameLabel = RequireLabel("UserName");
        _levelLabel = RequireLabel("StatusWnd_LevelTextBox");
        _CPTextLabel = RequireLabel("CPBar__text");
        _HPTextLabel = RequireLabel("HPBar__text");
        _MPTextLabel = RequireLabel("MPBar__text");
        _EXPTextLabel = RequireLabel("EXPBar__text");
        _CPBarBG = RequireElement("CPBar");
        _CPBar = RequireElement("CPBar__fill");
        _HPBarBG = RequireElement("HPBar");
        _HPBar = RequireElement("HPBar__fill");
        _MPBarBG = RequireElement("MPBar");
        _MPBar = RequireElement("MPBar__fill");
        _EXPBarBG = RequireElement("EXPBar");
        _EXPBar = RequireElement("EXPBar__fill");
        InterludeHudGaugeBarLabelStyle.WireNativeStatusWndCaptionShadows(_windowEle);

        VisualElement grip = RequireElement("StatusWndRightTex");
        if (grip != null)
        {
            grip.pickingMode = PickingMode.Position;
            grip.AddToClassList("hor-resize-handle");
            // A click (or the click that ends a resize drag) on the grip must not bubble to the window
            // root and target self; the original StatusWndRightTex is a size control, not a target area.
            grip.RegisterCallback<ClickEvent>(evt => evt.StopPropagation());
        }

        float minWidth = Mathf.Max(_statusWindowMinWidth, InterludeStatusWndWidth);
        AttachInvisibleHorizontalResize(grip, minWidth, _statusWindowMaxWidth);
        WireStatusGaugeLocalization();
    }

    VisualElement RequireElement(string elementName)
    {
        VisualElement element = _windowEle.Q<VisualElement>(elementName);
        if (element == null)
        {
            Debug.LogError("[StatusWindow] StatusWindow.uxml is missing element '" + elementName + "'.");
        }

        return element;
    }

    Label RequireLabel(string elementName)
    {
        Label label = _windowEle.Q<Label>(elementName);
        if (label == null)
        {
            Debug.LogError("[StatusWindow] StatusWindow.uxml is missing label '" + elementName + "'.");
        }

        return label;
    }

    /// <summary>StatusWnd.uc OnLButtonDown: self-target only when rect.nX + 13 &lt; X (left frame rail / plate edge).</summary>
    internal const float SelfTargetLeftInsetPx = 13f;

    /// <summary>StatusWnd.uc OnLButtonDown: self-target only when X &lt; rect.nX + rect.nWidth - 10 (right edge / size grip).</summary>
    internal const float SelfTargetRightInsetPx = 10f;

    /// <summary>
    /// Original StatusWnd.uc OnLButtonDown hit band, in window-local x:
    /// <c>rectWnd.nX + 13 &lt; X &amp;&amp; X &lt; rectWnd.nX + rectWnd.nWidth - 10</c>.
    /// </summary>
    internal static bool IsSelfTargetClickX(float localX, float windowWidth)
    {
        return localX > SelfTargetLeftInsetPx && localX < windowWidth - SelfTargetRightInsetPx;
    }

    private void OnStatusWindowClicked(ClickEvent evt)
    {
        if (evt.button != 0)
        {
            return;
        }

        float localX = _windowEle.WorldToLocal(evt.position).x;
        if (!IsSelfTargetClickX(localX, _windowEle.layout.width))
        {
            return;
        }

        SelectPlayerAsTarget();
        evt.StopPropagation();
    }

    private void SelectPlayerAsTarget()
    {
        PlayerEntity player = DomainPacketServices.LocalPlayer;
        if (player == null || TargetPacketServices.Targets == null)
        {
            return;
        }

        // Zone SelectTarget for self does not fan TargetSelected — set the local target window here.
        TargetPacketServices.Targets.SetTarget(
            new ObjectData(player.gameObject),
            "#ffffff");
        SendSelfTargetAction(player);
    }
}
