using System;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Interlude 128x16 discrete tick slider (6 ticks: 0..5 = Off..100%) matching AudioTab SliderCtrl
/// (L2UI_CH3 slider_back / slider_mark / slider_cursor / slider_cursor_down, Refs #2911).
/// </summary>
public sealed class OptionWndTickSlider : VisualElement
{
    public const int TickCount = 6;
    const float TrackWidth = 128f;
    const float ThumbWidth = 8f;

    readonly VisualElement _thumb;
    int _tick;
    bool _dragging;

    public event Action<int> TickChanged;
    public int Tick => _tick;

    public OptionWndTickSlider(string controlName, int initialTick = 0)
    {
        name = controlName;
        pickingMode = PickingMode.Position;
        AddToClassList("optionwnd-slider");

        float usable = TrackWidth - ThumbWidth;
        for (int i = 0; i < TickCount; i++)
        {
            VisualElement mark = new VisualElement
            {
                name = controlName + "_Mark_" + i,
                pickingMode = PickingMode.Ignore,
            };
            mark.AddToClassList("optionwnd-slider-mark");
            mark.style.left = usable * i / (TickCount - 1);
            Add(mark);
        }

        _thumb = new VisualElement
        {
            name = controlName + "_Thumb",
            pickingMode = PickingMode.Ignore,
        };
        _thumb.AddToClassList("optionwnd-slider-thumb");
        Add(_thumb);

        SetTickWithoutNotify(initialTick);

        RegisterCallback<PointerDownEvent>(OnPointerDown);
        RegisterCallback<PointerMoveEvent>(OnPointerMove);
        RegisterCallback<PointerUpEvent>(OnPointerUp);
        RegisterCallback<PointerCaptureOutEvent>(_ => EndDrag());
    }

    public void SetTickWithoutNotify(int tick)
    {
        _tick = Mathf.Clamp(tick, 0, TickCount - 1);
        float usable = TrackWidth - ThumbWidth;
        _thumb.style.left = usable * _tick / (TickCount - 1);
    }

    public void SetTick(int tick)
    {
        int clamped = Mathf.Clamp(tick, 0, TickCount - 1);
        bool changed = clamped != _tick;
        SetTickWithoutNotify(clamped);
        if (changed)
            TickChanged?.Invoke(_tick);
    }

    void OnPointerDown(PointerDownEvent evt)
    {
        if (evt.button != 0)
            return;
        _dragging = true;
        _thumb.AddToClassList("optionwnd-slider-thumb--down");
        this.CapturePointer(evt.pointerId);
        SetTickFromLocalX(evt.localPosition.x);
        evt.StopPropagation();
    }

    void OnPointerMove(PointerMoveEvent evt)
    {
        if (!_dragging)
            return;
        SetTickFromLocalX(evt.localPosition.x);
        evt.StopPropagation();
    }

    void OnPointerUp(PointerUpEvent evt)
    {
        if (!_dragging)
            return;
        if (this.HasPointerCapture(evt.pointerId))
            this.ReleasePointer(evt.pointerId);
        EndDrag();
        evt.StopPropagation();
    }

    void EndDrag()
    {
        _dragging = false;
        _thumb.RemoveFromClassList("optionwnd-slider-thumb--down");
    }

    void SetTickFromLocalX(float localX)
    {
        float width = resolvedStyle.width > 1f ? resolvedStyle.width : TrackWidth;
        float usable = Mathf.Max(1f, width - ThumbWidth);
        float t = Mathf.Clamp01((localX - ThumbWidth * 0.5f) / usable);
        int nextTick = Mathf.RoundToInt(t * (TickCount - 1));
        SetTick(nextTick);
    }
}
