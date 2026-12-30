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
    /// Drag anchor in the root's parent space: explicit pixel style if set, else visible top-left
    /// (worldBound), else pre-layout <see cref="VisualElement.layout"/>.
    /// </summary>
    static Vector2 ReadRootDragOrigin(VisualElement root)
    {
        Length leftLen = root.style.left.value;
        Length topLen = root.style.top.value;
        if (leftLen.unit == LengthUnit.Pixel && topLen.unit == LengthUnit.Pixel)
            return new Vector2(leftLen.value, topLen.value);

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
}
