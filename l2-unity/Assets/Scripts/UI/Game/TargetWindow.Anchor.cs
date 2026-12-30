using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// TargetStatusWnd screen position: one-time extracted slot placement, top-left anchor across
/// compact/expanded resizes, saved drag restore, and clamp-without-overwrite (Refs #1841).
/// </summary>
public partial class TargetWindow
{
    public const string PrefLeft = "fineage.ui.targetstatuswnd.left";
    public const string PrefTop = "fineage.ui.targetstatuswnd.top";

    bool _initialSlotPlaced;
    bool _prefsLoaded;
    bool _hasSavedTopLeft;
    float _savedTopLeftX;
    float _savedTopLeftY;
    bool _defaultTopLeftCaptured;
    float _defaultTopLeftX;
    float _defaultTopLeftY;
    VisualElement _hookedParent;

    void PlaceHostOnceAtExtractedSlot()
    {
        if (_initialSlotPlaced || _windowEle == null)
            return;

        if (!InterludeWindowLayout.PlaceOnly(_windowEle, TargetWindowLayoutName))
        {
            Debug.LogError(
                "[TargetWindow] TargetStatusWnd has no usable screen placement in WindowLayouts.json; " +
                "the target HUD cannot be placed.");
            return;
        }

        _initialSlotPlaced = true;
    }

    void LoadSavedTopLeft()
    {
        if (_prefsLoaded)
            return;

        _hasSavedTopLeft = PlayerPrefs.HasKey(PrefLeft) && PlayerPrefs.HasKey(PrefTop);
        if (_hasSavedTopLeft)
        {
            _savedTopLeftX = PlayerPrefs.GetFloat(PrefLeft);
            _savedTopLeftY = PlayerPrefs.GetFloat(PrefTop);
            if (float.IsNaN(_savedTopLeftX) || float.IsNaN(_savedTopLeftY))
                _hasSavedTopLeft = false;
        }

        _prefsLoaded = true;
    }

    /// <summary>
    /// Applies the saved (or default) top-left anchor, clamped into the parent panel for display only.
    /// Never calls <see cref="InterludeWindowLayout.PlaceOnly"/>; safe on every resize/target change.
    /// </summary>
    public void ApplyScreenPosition()
    {
        if (_windowEle == null)
            return;

        if (!TryGetKnownParentSize(out float parentWidth, out float parentHeight))
        {
            _windowEle.style.visibility = Visibility.Hidden;
            return;
        }

        LoadSavedTopLeft();

        float anchorLeft;
        float anchorTop;
        if (_hasSavedTopLeft)
        {
            anchorLeft = _savedTopLeftX;
            anchorTop = _savedTopLeftY;
        }
        else if (_defaultTopLeftCaptured)
        {
            anchorLeft = _defaultTopLeftX;
            anchorTop = _defaultTopLeftY;
        }
        else if (!TryReadTopLeftPixels(out anchorLeft, out anchorTop))
        {
            _windowEle.style.visibility = Visibility.Hidden;
            return;
        }
        else
        {
            _defaultTopLeftX = anchorLeft;
            _defaultTopLeftY = anchorTop;
            _defaultTopLeftCaptured = true;
        }

        if (!TryReadWindowSize(out float width, out float height))
        {
            _windowEle.style.visibility = Visibility.Hidden;
            return;
        }

        Vector2 display = ClampTopLeft(anchorLeft, anchorTop, width, height, parentWidth, parentHeight);

        _windowEle.style.translate = StyleKeyword.Null;
        _windowEle.style.right = StyleKeyword.Null;
        _windowEle.style.bottom = StyleKeyword.Null;
        _windowEle.style.left = display.x;
        _windowEle.style.top = display.y;
        _windowEle.style.visibility = Visibility.Visible;
    }

    /// <summary>End of a user drag: the only place that writes a new saved top-left.</summary>
    public void PersistDragPosition()
    {
        if (_windowEle == null)
            return;

        if (!TryReadTopLeftPixels(out float left, out float top))
            return;

        _savedTopLeftX = left;
        _savedTopLeftY = top;
        _hasSavedTopLeft = true;
        _prefsLoaded = true;
        PlayerPrefs.SetFloat(PrefLeft, left);
        PlayerPrefs.SetFloat(PrefTop, top);
        PlayerPrefs.Save();

        ApplyScreenPosition();
    }

    public static Vector2 ClampTopLeft(
        float left,
        float top,
        float width,
        float height,
        float parentWidth,
        float parentHeight)
    {
        float maxLeft = Mathf.Max(0f, parentWidth - width);
        float maxTop = Mathf.Max(0f, parentHeight - height);
        return new Vector2(
            Mathf.Clamp(left, 0f, maxLeft),
            Mathf.Clamp(top, 0f, maxTop));
    }

    void RegisterLayoutGeometryHooks()
    {
        if (_windowEle == null)
            return;

        VisualElement parent = _windowEle.parent;
        if (parent == _hookedParent)
            return;

        if (_hookedParent != null)
            _hookedParent.UnregisterCallback<GeometryChangedEvent>(OnParentGeometryChanged);
        if (parent != null)
            parent.RegisterCallback<GeometryChangedEvent>(OnParentGeometryChanged);
        _hookedParent = parent;
    }

    void OnParentGeometryChanged(GeometryChangedEvent _) => ApplyScreenPosition();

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

    bool TryReadWindowSize(out float width, out float height)
    {
        width = KnownSize(_windowEle.resolvedStyle.width, _windowEle.style.width.value);
        height = KnownSize(_windowEle.resolvedStyle.height, _windowEle.style.height.value);
        if (width <= 1f && InterludeWindowLayout.TryWindowSize(TargetWindowLayoutName, out float layoutW, out _))
            width = layoutW;
        if (height <= 1f)
            height = _expanded ? ExpandedPlateHeightPx : 46f;
        return width > 1f && height > 1f;
    }

    bool TryReadTopLeftPixels(out float left, out float top)
    {
        left = ReadAxis(_windowEle.style.left.value, _windowEle.resolvedStyle.left, _windowEle.layout.x);
        top = ReadAxis(_windowEle.style.top.value, _windowEle.resolvedStyle.top, _windowEle.layout.y);
        return !float.IsNaN(left) && !float.IsNaN(top);
    }

    static float ReadAxis(Length declared, float resolved, float layout)
    {
        if (declared.unit == LengthUnit.Pixel && !float.IsNaN(declared.value))
            return declared.value;
        if (!float.IsNaN(resolved))
            return resolved;
        if (!float.IsNaN(layout))
            return layout;
        return float.NaN;
    }

    /// <summary>Synchronous harness for EditMode tests (Refs #1841).</summary>
    public void BuildForEditModeTests(VisualElement hostRoot)
    {
        if (_windowEle != null && _windowEle.parent == hostRoot)
        {
            RegisterLayoutGeometryHooks();
            ApplyScreenPosition();
            return;
        }

        if (_windowEle != null)
            _windowEle.RemoveFromHierarchy();

        _initialSlotPlaced = false;
        _prefsLoaded = false;
        _defaultTopLeftCaptured = false;
        _hasSavedTopLeft = false;

        LoadAssets();
        _root = hostRoot;
        _windowEle = _windowTemplate.Instantiate().Q("TargetStatusWnd");
        if (_windowEle == null)
            _windowEle = _windowTemplate.Instantiate()[0];
        hostRoot.Add(_windowEle);
        _windowEle.style.visibility = Visibility.Hidden;

        InterludeHudLeftFrameRail.PaintRootGutter(_windowEle, TargetWindowLayoutName);
        PlaceHostOnceAtExtractedSlot();
        LoadSavedTopLeft();
        RegisterLayoutGeometryHooks();
        ApplyScreenPosition();

        _nameLabel = _windowEle.Q<Label>("UserName");
        _expandButton = _windowEle.Q<Button>("ExpandBtn");
        _propertiesRow = _windowEle.Q<VisualElement>("NpcInfo");
        _effectsRow = _windowEle.Q<VisualElement>("EffectsRow");
        _clanRows = _windowEle.Q<VisualElement>("ClanRows");
        _HPBarBG = _windowEle.Q<VisualElement>("barHP");
        _HPBar = _windowEle.Q<VisualElement>("barHP__fill");
    }
}