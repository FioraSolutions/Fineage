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

    /// <summary>Interlude compact and expanded plates share the same authored width (native USS + xdat).</summary>
    public const float TargetStatusWndWidthPx = 176f;

    bool _initialSlotPlaced;
    bool _prefsLoaded;
    bool _hasSavedTopLeft;
    float _savedTopLeftX;
    float _savedTopLeftY;
    VisualElement _hookedParent;
    DragManipulator _dragManipulator;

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
    /// Applies saved drag as pixel top-left (clamped for display), or leaves undragged windows on
    /// TOP_CENTER percent translate from PlaceOnly / USS. Never calls PlaceOnly again.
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

        if (!_hasSavedTopLeft)
        {
            _windowEle.style.visibility = Visibility.Visible;
            return;
        }

        if (!TryReadWindowSize(out float width, out float height))
        {
            _windowEle.style.visibility = Visibility.Hidden;
            return;
        }

        Vector2 display = ClampTopLeft(_savedTopLeftX, _savedTopLeftY, width, height, parentWidth, parentHeight);
        ApplyPixelTopLeftTogether(display.x, display.y);
        _windowEle.style.visibility = Visibility.Visible;
    }

    static void ApplyPixelTopLeftTogether(VisualElement host, float left, float top)
    {
        host.style.right = StyleKeyword.Null;
        host.style.bottom = StyleKeyword.Null;
        host.style.left = left;
        host.style.top = top;
        host.style.translate = new Translate(new Length(0f, LengthUnit.Pixel), new Length(0f, LengthUnit.Pixel));
    }

    void ApplyPixelTopLeftTogether(float left, float top) => ApplyPixelTopLeftTogether(_windowEle, left, top);

    /// <summary>
    /// Drag start: snap visible top-left from <see cref="VisualElement.worldBound"/> into parent space
    /// so the first move does not jump (percent translate vs layout.x mismatch, UI scale).
    /// </summary>
    void OnTargetWindowDragStarted()
    {
        if (_windowEle == null || !TryReadTopLeftFromWorldInParent(out float left, out float top))
            return;
        ApplyPixelTopLeftTogether(left, top);
    }

    /// <summary>End of a user drag: saves the unclamped top-left, never the clamped display coords.</summary>
    public void PersistDragPosition()
    {
        if (_windowEle == null)
            return;

        if (!TryReadTopLeftFromWorldInParent(out float left, out float top)
            && !TryReadDraggedStyleTopLeft(out left, out top))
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

    bool TryReadDraggedStyleTopLeft(out float left, out float top)
    {
        left = ReadAxis(_windowEle.style.left.value, _windowEle.resolvedStyle.left, float.NaN);
        top = ReadAxis(_windowEle.style.top.value, _windowEle.resolvedStyle.top, float.NaN);
        return !float.IsNaN(left) && !float.IsNaN(top)
            && _windowEle.style.left.value.unit == LengthUnit.Pixel;
    }

    /// <summary>Visible top-left in parent coordinates (matches worldBound on screen).</summary>
    internal bool TryReadTopLeftFromWorldInParent(out float left, out float top)
    {
        left = 0f;
        top = 0f;
        if (_windowEle == null)
            return false;
        VisualElement parent = _windowEle.parent;
        if (parent == null)
            return false;

        Rect world = _windowEle.worldBound;
        Vector2 local = parent.WorldToLocal(new Vector2(world.xMin, world.yMin));
        left = local.x;
        top = local.y;
        return !float.IsNaN(left) && !float.IsNaN(top);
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

    void WireTargetWindowDragManipulator()
    {
        if (_windowEle == null || _dragManipulator != null)
            return;
        _dragManipulator = new DragManipulator(_windowEle, _windowEle, PersistDragPosition, OnTargetWindowDragStarted);
        _windowEle.AddManipulator(_dragManipulator);
    }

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
    public void BuildForEditModeTests(VisualElement hostRoot, bool wireDragManipulator = false)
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
        _hasSavedTopLeft = false;
        _dragManipulator = null;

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

        if (wireDragManipulator)
            WireTargetWindowDragManipulator();

        _nameLabel = _windowEle.Q<Label>("UserName");
        _expandButton = _windowEle.Q<Button>("ExpandBtn");
        _propertiesRow = _windowEle.Q<VisualElement>("NpcInfo");
        _effectsRow = _windowEle.Q<VisualElement>("EffectsRow");
        _clanRows = _windowEle.Q<VisualElement>("ClanRows");
        _HPBarBG = _windowEle.Q<VisualElement>("barHP");
        _HPBar = _windowEle.Q<VisualElement>("barHP__fill");
    }
}