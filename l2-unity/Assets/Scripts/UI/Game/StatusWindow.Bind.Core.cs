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

        VisualElement grip = RequireElement("StatusWndRightTex");
        if (grip != null)
        {
            grip.pickingMode = PickingMode.Position;
            grip.AddToClassList("hor-resize-handle");
        }

        float minWidth = Mathf.Max(_statusWindowMinWidth, InterludeStatusWndWidth);
        AttachInvisibleHorizontalResize(grip, minWidth, _statusWindowMaxWidth);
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

    private void OnStatusWindowClicked(ClickEvent evt)
    {
        if (evt.button != 0)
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
