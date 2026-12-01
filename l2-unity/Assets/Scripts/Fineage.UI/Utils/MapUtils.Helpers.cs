using UnityEngine;
using UnityEngine.UIElements;

public static partial class MapUtils
{
    public static bool PlaceMarkerOnMap(ref Vector2 offset , VisualElement map, VisualElement marker, Vector2 mapPos, Vector2 mapSizeFromWorldToMap,
                     float markerPivotX = 0.5f, float markerPivotY = 0.5f, bool worldYIsBottom = false)
    {
        float uiMapW = ElementWidth(map);
        float uiMapH = ElementHeight(map);

        if (uiMapW <= 0f || uiMapH <= 0f) return false;
        if (mapSizeFromWorldToMap.x <= 0f || mapSizeFromWorldToMap.y <= 0f) return false;

        float sx = uiMapW / mapSizeFromWorldToMap.x;
        float sy = uiMapH / mapSizeFromWorldToMap.y;

        float x = mapPos.x * sx;
        float y = mapPos.y * sy;

        if (worldYIsBottom)
            y = uiMapH - y;

        float mw = ElementWidth(marker);
        float mh = ElementHeight(marker);
        if (mw <= 0f) mw = 32f;
        if (mh <= 0f) mh = 32f;

        float left = x - mw * markerPivotX;
        float top = y - mh * markerPivotY;

        const float eps = 0.5f;
        float currentLeft = marker.style.left.keyword == StyleKeyword.Null
            ? marker.layout.x
            : marker.style.left.value.value;
        float currentTop = marker.style.top.keyword == StyleKeyword.Null
            ? marker.layout.y
            : marker.style.top.value.value;

        if (Mathf.Abs(currentLeft - left) <= eps && Mathf.Abs(currentTop - top) <= eps)
            return false;

        marker.style.left = left;
        marker.style.top = top;
        return true;
    }

    public static void PanViewportToMarker(ref Vector2 offset , VisualElement map, VisualElement viewport, VisualElement marker, float padding = 0f)
    {
        float mapW = ElementWidth(map);
        float mapH = ElementHeight(map);
        float viewW = ElementWidth(viewport);
        float viewH = ElementHeight(viewport);
        if (mapW <= 0f || mapH <= 0f || viewW <= 0f || viewH <= 0f)
            return;

        float markerLeft = marker.style.left.keyword == StyleKeyword.Null
            ? marker.layout.x
            : marker.style.left.value.value;
        float markerTop = marker.style.top.keyword == StyleKeyword.Null
            ? marker.layout.y
            : marker.style.top.value.value;
        float mw = ElementWidth(marker);
        float mh = ElementHeight(marker);
        if (mw <= 0f) mw = 32f;
        if (mh <= 0f) mh = 32f;

        float markerCenterX = markerLeft + mw * 0.5f;
        float markerCenterY = markerTop + mh * 0.5f;

        float desiredX = markerCenterX - viewW * 0.5f;
        float desiredY = markerCenterY - viewH * 0.5f;
        if (padding != 0f)
        {
            desiredX += Mathf.Sign(markerCenterX - viewW * 0.5f) * padding;
            desiredY += Mathf.Sign(markerCenterY - viewH * 0.5f) * padding;
        }

        float maxOffsetX = Mathf.Max(0f, mapW - viewW);
        float maxOffsetY = Mathf.Max(0f, mapH - viewH);

        desiredX = Mathf.Clamp(desiredX, 0f, maxOffsetX);
        desiredY = Mathf.Clamp(desiredY, 0f, maxOffsetY);

        offset.x = desiredX;
        offset.y = desiredY;

        map.style.left = -desiredX;
        map.style.top = -desiredY;
    }

    static float ElementWidth(VisualElement element)
    {
        if (element == null) return 0f;
        float w = element.layout.width;
        if (w > 0f) return w;
        if (element.style.width.keyword == StyleKeyword.Null) return element.resolvedStyle.width;
        return element.style.width.value.unit == LengthUnit.Pixel ? element.style.width.value.value : element.resolvedStyle.width;
    }

    static float ElementHeight(VisualElement element)
    {
        if (element == null) return 0f;
        float h = element.layout.height;
        if (h > 0f) return h;
        if (element.style.height.keyword == StyleKeyword.Null) return element.resolvedStyle.height;
        return element.style.height.value.unit == LengthUnit.Pixel ? element.style.height.value.value : element.resolvedStyle.height;
    }
}
