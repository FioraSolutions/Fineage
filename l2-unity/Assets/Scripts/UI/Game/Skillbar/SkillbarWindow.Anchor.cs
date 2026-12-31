using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// #2927: orientation-independent ShortcutWnd layout.
/// The saved anchor is the BottomRight corner of the window (the corner Interlude keeps on rotate),
/// so it does not depend on which orientation was active when it was saved.
/// Only the end of a user drag writes a new anchor. Rotation writes only the orientation.
/// Clamping (screen edges, resize, expanded bars) only moves the displayed rectangle.
/// </summary>
public partial class SkillbarWindow
{
    public const string PrefAnchorRight = "fineage.ui.skillbar.anchor_right";
    public const string PrefAnchorBottom = "fineage.ui.skillbar.anchor_bottom";
    public const string PrefLayoutV2 = "fineage.ui.skillbar.layout_v2";

    const float ExtraBarThicknessPx = InterludeHudLeftFrameRail.ShortcutWndHorizontalHeightPx;

    bool _anchorLoaded;
    bool _hasAnchor;
    float _anchorRight;
    float _anchorBottom;
    VisualElement _hookedParent;
    bool _stateLoaded;

    static float BarWidthFor(bool vertical)
    {
        return vertical
            ? InterludeHudLeftFrameRail.ShortcutWndVerticalWidthPx
            : InterludeHudLeftFrameRail.ShortcutWndHorizontalWidthPx;
    }

    static float BarHeightFor(bool vertical)
    {
        return vertical
            ? InterludeHudLeftFrameRail.ShortcutWndVerticalHeightPx
            : InterludeHudLeftFrameRail.ShortcutWndHorizontalHeightPx;
    }

    /// <summary>Parent (panel) size only when it is really known; never falls back to Screen.</summary>
    bool TryGetKnownParentSize(out float parentWidth, out float parentHeight)
    {
        parentWidth = 0f;
        parentHeight = 0f;
        VisualElement parent = _windowEle?.parent;
        if (parent == null)
            return false;

        parentWidth = KnownSize(parent.resolvedStyle.width, parent.style.width.value);
        parentHeight = KnownSize(parent.resolvedStyle.height, parent.style.height.value);
        return parentWidth > 1f && parentHeight > 1f;
    }

    static float KnownSize(float resolved, Length declared)
    {
        if (!float.IsNaN(resolved) && resolved > 1f)
            return resolved;
        if (declared.unit == LengthUnit.Pixel && declared.value > 1f)
            return declared.value;
        return 0f;
    }

    /// <summary>True when <paramref name="element"/> is <paramref name="root"/> or a descendant of it.</summary>
    static bool IsAttachedToRoot(VisualElement element, VisualElement root)
    {
        if (element == null || root == null)
            return false;
        for (VisualElement p = element; p != null; p = p.parent)
        {
            if (p == root)
                return true;
        }
        return false;
    }

    void EnsureAnchorLoaded(float parentWidth, float parentHeight)
    {
        if (_anchorLoaded)
            return;

        if (PlayerPrefs.GetInt(PrefLayoutV2, 0) == 1)
        {
            _hasAnchor = PlayerPrefs.HasKey(PrefAnchorRight) && PlayerPrefs.HasKey(PrefAnchorBottom);
            if (_hasAnchor)
            {
                _anchorRight = PlayerPrefs.GetFloat(PrefAnchorRight);
                _anchorBottom = PlayerPrefs.GetFloat(PrefAnchorBottom);
                if (float.IsNaN(_anchorRight) || float.IsNaN(_anchorBottom))
                    _hasAnchor = false;
            }
            _anchorLoaded = true;
            return;
        }

        // Legacy (left, top) migration needs the real panel size; retry on the next layout pass.
        if (parentWidth <= 1f || parentHeight <= 1f)
            return;

        if (PlayerPrefs.HasKey(PrefLeft) && PlayerPrefs.HasKey(PrefTop))
        {
            float left = PlayerPrefs.GetFloat(PrefLeft);
            float top = PlayerPrefs.GetFloat(PrefTop);
            if (!float.IsNaN(left) && !float.IsNaN(top))
            {
                // The saved top-left belongs to the orientation that was active when it was saved.
                // If that rectangle is off-screen for the saved orientation, the coordinates were
                // written in the other orientation: use that one instead.
                bool interpretedVertical = _vertical;
                if (!IsOnScreen(left, top, BarWidthFor(_vertical), BarHeightFor(_vertical), parentWidth, parentHeight)
                    && IsOnScreen(left, top, BarWidthFor(!_vertical), BarHeightFor(!_vertical), parentWidth, parentHeight))
                {
                    interpretedVertical = !_vertical;
                }

                float w = BarWidthFor(interpretedVertical);
                float h = BarHeightFor(interpretedVertical);
                if (!interpretedVertical)
                    left = MigrateLegacyMenuDockLeftIfNeeded(left, top, w, h, parentWidth, parentHeight);

                _anchorRight = left + w;
                _anchorBottom = top + h;
                _hasAnchor = true;
                PlayerPrefs.SetFloat(PrefAnchorRight, _anchorRight);
                PlayerPrefs.SetFloat(PrefAnchorBottom, _anchorBottom);
            }
        }

        PlayerPrefs.SetInt(PrefLayoutV2, 1);
        PlayerPrefs.Save();
        _anchorLoaded = true;
    }

    /// <summary>
    /// Places the window from the saved BottomRight anchor and current orientation.
    /// Clamps the full visible box (including expanded extra bars) into the panel without
    /// touching the saved anchor. Keeps the window hidden while the panel size is unknown.
    /// </summary>
    public void ApplyLayout()
    {
        if (_windowEle == null)
            return;

        // Saved orientation/expanded state not loaded yet (BuildWindow waits a frame before
        // LoadPersistedState): never migrate or lay out with default values.
        if (!_stateLoaded)
        {
            _windowEle.style.visibility = Visibility.Hidden;
            return;
        }

        if (!TryGetKnownParentSize(out float parentWidth, out float parentHeight))
        {
            _windowEle.style.visibility = Visibility.Hidden;
            return;
        }

        EnsureAnchorLoaded(parentWidth, parentHeight);

        float barWidth = BarWidthFor(_vertical);
        float barHeight = BarHeightFor(_vertical);
        float anchorRight;
        float anchorBottom;
        if (_hasAnchor)
        {
            anchorRight = _anchorRight;
            anchorBottom = _anchorBottom;
        }
        else
        {
            // Default dock: right edge MenuWndWidthPx from the panel right, bottom edge at the panel bottom.
            anchorRight = parentWidth - InterludeHudLeftFrameRail.MenuWndWidthPx;
            anchorBottom = parentHeight;
        }

        Vector2 pos = ClampWindowToVisibleBox(
            anchorRight - barWidth,
            anchorBottom - barHeight,
            _vertical,
            _expandedSkillbarCount,
            parentWidth,
            parentHeight);

        _windowEle.style.translate = new Translate(0f, 0f);
        _windowEle.style.right = StyleKeyword.Auto;
        _windowEle.style.bottom = StyleKeyword.Auto;
        _windowEle.style.left = pos.x;
        _windowEle.style.top = pos.y;
        _windowEle.style.visibility = Visibility.Visible;
    }

    /// <summary>
    /// Clamps the window so that the whole visible ShortcutWnd, including <paramref name="expandedCount"/>
    /// extra bars (extra rows grow upward when horizontal, extra columns grow leftward when vertical),
    /// stays inside the panel.
    /// </summary>
    public static Vector2 ClampWindowToVisibleBox(
        float left,
        float top,
        bool vertical,
        int expandedCount,
        float parentWidth,
        float parentHeight)
    {
        float barWidth = BarWidthFor(vertical);
        float barHeight = BarHeightFor(vertical);
        float extra = Mathf.Max(0, expandedCount) * ExtraBarThicknessPx;

        float minLeft = vertical ? extra : 0f;
        float minTop = vertical ? 0f : extra;
        float maxLeft = Mathf.Max(minLeft, parentWidth - barWidth);
        float maxTop = Mathf.Max(minTop, parentHeight - barHeight);

        return new Vector2(
            Mathf.Clamp(left, minLeft, maxLeft),
            Mathf.Clamp(top, minTop, maxTop));
    }

    /// <summary>End of a user drag: the only place that saves a new anchor.</summary>
    public void PersistPosition()
    {
        if (_windowEle == null)
            return;
        if (!TryGetKnownParentSize(out float parentWidth, out float parentHeight))
            return;

        EnsureAnchorLoaded(parentWidth, parentHeight);

        if (!TryReadDisplayedPosition(out float left, out float top))
            return;

        _anchorRight = left + BarWidthFor(_vertical);
        _anchorBottom = top + BarHeightFor(_vertical);
        _hasAnchor = true;
        _anchorLoaded = true;
        PlayerPrefs.SetFloat(PrefAnchorRight, _anchorRight);
        PlayerPrefs.SetFloat(PrefAnchorBottom, _anchorBottom);
        PlayerPrefs.SetInt(PrefLayoutV2, 1);
        PlayerPrefs.Save();

        // Keep an expanded extra column/row from staying off-screen until the next layout pass.
        ApplyLayout();
    }

    bool TryReadDisplayedPosition(out float left, out float top)
    {
        left = ReadAxis(_windowEle.style.left.value, _windowEle.resolvedStyle.left);
        top = ReadAxis(_windowEle.style.top.value, _windowEle.resolvedStyle.top);
        return !float.IsNaN(left) && !float.IsNaN(top);
    }

    static float ReadAxis(Length declared, float resolved)
    {
        if (declared.unit == LengthUnit.Pixel && !float.IsNaN(declared.value))
            return declared.value;
        return resolved;
    }

    /// <summary>
    /// Only the parent panel size matters (bar size comes from constants). Do NOT listen on the window
    /// itself: GeometryChangedEvent also fires when only left/top change, which would snap a drag
    /// back to the saved anchor.
    /// </summary>
    void RegisterLayoutGeometryHooks()
    {
        if (_windowEle == null)
            return;

        VisualElement parent = _windowEle.parent;
        if (parent != _hookedParent)
        {
            if (_hookedParent != null)
                _hookedParent.UnregisterCallback<GeometryChangedEvent>(OnLayoutGeometryChanged);
            if (parent != null)
                parent.RegisterCallback<GeometryChangedEvent>(OnLayoutGeometryChanged);
            _hookedParent = parent;
        }
    }

    void OnLayoutGeometryChanged(GeometryChangedEvent evt)
    {
        ApplyLayout();
    }

    public override void ShowWindow()
    {
        base.ShowWindow();
        // GeometryChanged may not fire again when a hidden window is shown; if the panel size is
        // already known, lay out and reveal immediately.
        ApplyLayout();
    }
}
