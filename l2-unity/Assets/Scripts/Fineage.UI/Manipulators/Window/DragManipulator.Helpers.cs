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
            if (ve is Button || ve.ClassListContains("hor-resize-handle") || ve.ClassListContains("target-property-icon"))
                return true;
        }
        return false;
    }

    /// <summary>Visible top-left in parent space (worldBound), before layout catches up to new styles.</summary>
    static bool TryReadVisibleTopLeftInParent(VisualElement root, out Vector2 topLeft)
    {
        topLeft = default;
        VisualElement parent = root.parent;
        if (parent == null)
            return false;

        Rect world = root.worldBound;
        Vector2 local = parent.WorldToLocal(new Vector2(world.xMin, world.yMin));
        if (float.IsNaN(local.x) || float.IsNaN(local.y))
            return false;
        topLeft = local;
        return true;
    }

}
