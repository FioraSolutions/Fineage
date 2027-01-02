using System;
using System.Collections;
using UnityEngine.UIElements;
using UnityEngine;

public partial class L2ToolTip : L2PopupWindow
{
    const float TooltipEdgeGapPx = 4f;

    protected override void LoadAssets()
    {
        _windowTemplate = LoadAsset("Data/UI/_Elements/Template/Tooltip");
    }

    protected override IEnumerator BuildWindow(VisualElement root)
    {
        InitWindow(root);

        yield return new WaitForEndOfFrame();

        _title = GetLabelById("Title");
    }

    public static Vector2 ComputeTooltipPosition(
        Rect targetBounds,
        Vector2 tooltipSize,
        Rect viewportBounds,
        float gap = TooltipEdgeGapPx)
    {
        float x = targetBounds.xMin;
        float maxX = Mathf.Max(viewportBounds.xMin, viewportBounds.xMax - tooltipSize.x);
        x = Mathf.Clamp(x, viewportBounds.xMin, maxX);

        float y = targetBounds.yMin - tooltipSize.y - gap;
        if (y < viewportBounds.yMin)
            y = targetBounds.yMax + gap;

        float maxY = Mathf.Max(viewportBounds.yMin, viewportBounds.yMax - tooltipSize.y);
        y = Mathf.Clamp(y, viewportBounds.yMin, maxY);

        return new Vector2(x, y);
    }

    public void UpdateTooltip(string title, VisualElement target)
    {
        if (_windowEle == null || _title == null)
            return;

        _windowEle.style.left = -1000;
        _windowEle.style.opacity = 0;

        _tooltipTarget = target;

        ShowWindow();
        TooltipLifecycle.WatchSource(target, ForceHide);

        if (_updateStyleCoroutine != null)
        {
            StopCoroutine(_updateStyleCoroutine);
        }

        _updateStyleCoroutine = StartCoroutine(UpdateToolTipCoroutine(title, target));
    }

    IEnumerator UpdateToolTipCoroutine(string title, VisualElement target)
    {
        while (true)
        {
            if (target == null || !TooltipLifecycle.IsInteractable(target))
            {
                ForceHide();
                yield break;
            }

            _title.text = title;

            yield return new WaitForEndOfFrame();

            float width = _windowEle.resolvedStyle.width;
            float height = _windowEle.resolvedStyle.height;
            if (float.IsNaN(width) || float.IsNaN(height) || height <= 0f)
                continue;

            Rect viewport = _windowEle.panel?.visualTree != null && _windowEle.panel.visualTree.worldBound.width > 0f
                ? _windowEle.panel.visualTree.worldBound
                : new Rect(0f, 0f, Screen.width, Screen.height);

            Vector2 pos = ComputeTooltipPosition(target.worldBound, new Vector2(width, height), viewport);
            _windowEle.style.left = pos.x;
            _windowEle.style.top = pos.y;

            _windowEle.style.opacity = 1;
        }
    }

    public void HideWindow(VisualElement exitElement)
    {
        if (exitElement == _tooltipTarget)
            ForceHide();
    }

    public bool IsShowingFor(VisualElement source) =>
        source != null && _tooltipTarget == source && IsWindowVisible;

    public void ForceHideIfTargetWithin(VisualElement ancestor)
    {
        if (_tooltipTarget == null || ancestor == null)
            return;

        for (VisualElement node = _tooltipTarget; node != null; node = node.parent)
        {
            if (node != ancestor)
                continue;
            ForceHide();
            return;
        }
    }

    public void ForceHide()
    {
        TooltipLifecycle.Unwatch(ForceHide);
        _tooltipTarget = null;
        base.HideWindow();
        if (_updateStyleCoroutine != null)
        {
            StopCoroutine(_updateStyleCoroutine);
            _updateStyleCoroutine = null;
        }
    }
}
