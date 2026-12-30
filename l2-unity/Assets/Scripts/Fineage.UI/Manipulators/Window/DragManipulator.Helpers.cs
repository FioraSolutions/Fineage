using System;
using UnityEngine;
using UnityEngine.UIElements;

public partial class DragManipulator : PointerManipulator
{
    void OnPointerMove(PointerMoveEvent evt)
    {
        if (!target.HasPointerCapture(evt.pointerId))
            return;

        dragged = true;
        Vector2 delta = (Vector2)evt.position - _startMousePosition;
        _root.style.left = _startPosition.x + delta.x;
        _root.style.top = _startPosition.y + delta.y;
        _root.style.right = StyleKeyword.Null;
        _root.style.bottom = StyleKeyword.Null;
        evt.StopPropagation();
    }

    void OnPointerUp(PointerUpEvent evt)
    {
        if (!target.HasPointerCapture(evt.pointerId) || !CanStopManipulation(evt))
            return;

        bool endedDrag = dragged;
        target.ReleasePointer(evt.pointerId);
        evt.StopPropagation();
        if (endedDrag)
            _onDragEnded?.Invoke();
    }

    void OnPointerCaptureOut(PointerCaptureOutEvent _)
    {
        dragged = false;
    }

    bool IsUnderButton(VisualElement ve)
    {
        for (; ve != null && ve != target; ve = ve.parent)
        {
            if (ve is Button || ve.ClassListContains("hor-resize-handle"))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Opt-in via <see cref="DragManipulator"/> <c>onDragStarted</c> only (e.g. TargetWindow).
    /// Reads explicit pixel left/top when the StyleLength keyword is defined, else visible top-left.
    /// </summary>
    static Vector2 ReadRootDragOriginAfterDragStarted(VisualElement root)
    {
        if (TryReadDefinedPixelTopLeft(root, out Vector2 pixel))
            return pixel;

        VisualElement parent = root.parent;
        if (parent != null)
        {
            Rect world = root.worldBound;
            Vector2 local = parent.WorldToLocal(new Vector2(world.xMin, world.yMin));
            if (!float.IsNaN(local.x) && !float.IsNaN(local.y))
                return local;
        }

        return new Vector2(root.layout.x, root.layout.y);
    }

    static bool TryReadDefinedPixelTopLeft(VisualElement root, out Vector2 topLeft)
    {
        topLeft = default;
        if (!TryReadDefinedPixelLength(root.style.left, out float left)
            || !TryReadDefinedPixelLength(root.style.top, out float top))
            return false;
        topLeft = new Vector2(left, top);
        return true;
    }

    static bool TryReadDefinedPixelLength(StyleLength length, out float pixels)
    {
        pixels = 0f;
        if (length.keyword == StyleKeyword.Undefined || length.keyword == StyleKeyword.Auto)
            return false;
        if (length.value.unit != LengthUnit.Pixel)
            return false;
        pixels = length.value.value;
        return true;
    }
}
