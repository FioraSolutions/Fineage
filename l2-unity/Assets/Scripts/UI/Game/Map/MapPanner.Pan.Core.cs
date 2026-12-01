using UnityEngine;
using UnityEngine.UIElements;

public partial class MapPanner
{
    public void UpdateMarker(bool isHideWindow)
    {
        MoveMarker(isHideWindow);
    }

    private void MoveMarker(bool isHideWindow)
    {
        if (_map == null || _marker == null || _isDisabled || isHideWindow) return;

        if (!L2MapLocalPlayer.TryMapPlaneFromLocalPlayer(out Vector2 l2XY))
        {
            Debug.LogError("[MapPanner] Local player Identity missing; cannot project world-map marker.");
            return;
        }

        LastL2XY = l2XY;
        Vector2 mapPx = DetailedMapProjection.ProjectWorldMapPixel(l2XY.x, l2XY.y);

        MapUtils.PlaceMarkerOnMap(ref offset, _map, _marker, mapPx, MapPixelSize);
        // Only ShowWindow / Current Loc snap the camera — free pan otherwise (same as retail).
        if (_isManualUpdate)
        {
            _isManualUpdate = false;
            MapUtils.PanViewportToMarker(ref offset, _map, _viewport, _marker);
        }
    }

    public Vector2 LastL2XY { get; private set; }

    private void OnMarkerGeometryChanged(GeometryChangedEvent evt)
    {
        if (_isDisabled) return;

        if (_isManualUpdate)
        {
            _isManualUpdate = false;
            MapUtils.PanViewportToMarker(ref offset, _map, _viewport, _marker);
        }
    }
}
