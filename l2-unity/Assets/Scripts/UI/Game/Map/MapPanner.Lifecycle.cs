using UnityEngine.UIElements;
using UnityEngine;

public partial class MapPanner
{
    public void SetElements(VisualElement viewport, VisualElement map, VisualElement minmapElement , Button buttonLocation)
    {
        _viewport = viewport;
        _viewport.pickingMode = PickingMode.Position;
        _marker = minmapElement;
        _map = map;
        // Map covers the hole; Ignore lets pan hit the viewport, hotspots stay pickable.
        _map.pickingMode = PickingMode.Ignore;
        _marker.pickingMode = PickingMode.Ignore;
        _buttonLocation = buttonLocation;
        // Current Loc is MapWindow.OnClickMyLoc → SnapToPlayer (retail AdjustMapToPlayerPosition).
        _marker.RegisterCallback<GeometryChangedEvent>(OnMarkerGeometryChanged);
        _viewport.RegisterCallback<GeometryChangedEvent>(MoveMarkerToPoint);
    }

    /// <summary>World-map Current Loc / OnShow — place pin then center the viewport on it.</summary>
    public void SnapToPlayer()
    {
        if (_isDisabled)
            return;
        SetManualUpdate(true);
        UpdateMarker(false);
    }

    /// <summary>Center the world map on an L2 plane point (Party Loc / Target Loc).</summary>
    public void SnapToWorldL2(float l2X, float l2Y)
    {
        if (_isDisabled || _map == null || _viewport == null)
            return;

        Vector2 mapPx = DetailedMapProjection.ProjectWorldMapPixel(l2X, l2Y);
        float mapW = _map.style.width.value.value;
        float mapH = _map.style.height.value.value;
        if (mapW <= 0f)
            mapW = _map.layout.width;
        if (mapH <= 0f)
            mapH = _map.layout.height;
        float viewW = _viewport.layout.width > 0f ? _viewport.layout.width : MapPanner.ViewWidthPixels;
        float viewH = _viewport.layout.height > 0f ? _viewport.layout.height : MapPanner.ViewHeightPixels;
        if (mapW <= 0f || mapH <= 0f || viewW <= 0f || viewH <= 0f)
            return;

        float desiredX = Mathf.Clamp(mapPx.x - viewW * 0.5f, 0f, Mathf.Max(0f, mapW - viewW));
        float desiredY = Mathf.Clamp(mapPx.y - viewH * 0.5f, 0f, Mathf.Max(0f, mapH - viewH));
        offset.x = desiredX;
        offset.y = desiredY;
        _map.style.left = -desiredX;
        _map.style.top = -desiredY;
    }

    public VisualElement MapElement => _map;

    public void SetManualUpdate(bool isManualUpdate)
    {
        _isManualUpdate = isManualUpdate;
    }

    public void SetDisabled(bool disabled)
    {
        _isDisabled = disabled;
    }

    public void RegisterCallback()
    {

        _viewport.RegisterCallback<PointerDownEvent>(OnPointerDown);
        _viewport.RegisterCallback<PointerMoveEvent>(OnPointerMove);
        _viewport.RegisterCallback<PointerUpEvent>(OnPointerUp);
        _viewport.RegisterCallback<PointerCancelEvent>(OnPointerCancel);

    }

    void UnRegisterCallback()
    {
        if (_viewport != null)
        {
            _viewport.UnregisterCallback<PointerDownEvent>(OnPointerDown);
            _viewport.UnregisterCallback<PointerMoveEvent>(OnPointerMove);
            _viewport.UnregisterCallback<PointerUpEvent>(OnPointerUp);
            _viewport.UnregisterCallback<PointerCancelEvent>(OnPointerCancel);
        }
    }

    void MoveMarkerToPoint(GeometryChangedEvent up)
    {
        MoveMarker(false);

    }

}
