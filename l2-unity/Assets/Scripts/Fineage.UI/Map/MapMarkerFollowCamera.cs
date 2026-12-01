using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Rotates map player pins from look yaw supplied by the host window
/// (<c>CameraPacketServices.Controller</c> — same forward as QuestRadarHud).
/// Lives in Fineage.UI; must not reference CameraController directly.
/// </summary>
public class MapMarkerFollowCamera
{
    /// <summary>
    /// MinimapPos tip faces up in the PNG. Map UI +X = L2 X = Unity +Z (yaw 0), so
    /// tip-up is Unity west — add +90° so Unity north (yaw 0) points right on the map.
    /// </summary>
    public float rotationOffset = 90f;

    VisualElement _worldMarker;
    VisualElement _detailedMarker;
    float _lastAngle = float.NaN;

    public void SetElement(VisualElement marker)
    {
        _worldMarker = marker;
        PrepareMarker(_worldMarker);
    }

    public void SetDetailedMarker(VisualElement marker)
    {
        _detailedMarker = marker;
        PrepareMarker(_detailedMarker);
        // Town layer used town_pin (no facing); MinimapPos is the Interlude my-loc arrow.
        if (_detailedMarker != null)
        {
            Texture2D arrow = Resources.Load<Texture2D>("Data/UI/Map/MinimapPos");
            if (arrow != null)
                _detailedMarker.style.backgroundImage = new StyleBackground(arrow);
            else
                Debug.LogError("[MapMarker] missing Data/UI/Map/MinimapPos for detailed-map player pin.");
        }
    }

    static void PrepareMarker(VisualElement marker)
    {
        if (marker == null)
            return;
        marker.style.transformOrigin = new TransformOrigin(Length.Percent(50f), Length.Percent(50f));
    }

    public void TurnUpdate(bool isWindowHide, float lookYawDeg)
    {
        if (isWindowHide)
            return;

        float angle = NormalizeAngle(lookYawDeg + rotationOffset);
        if (Mathf.Approximately(angle, _lastAngle))
            return;
        _lastAngle = angle;

        ApplyRotate(_worldMarker, angle);
        ApplyRotate(_detailedMarker, angle);
    }

    public void ManualTurnUpdate(float lookYawDeg) => TurnUpdate(false, lookYawDeg);

    static void ApplyRotate(VisualElement marker, float angleDeg)
    {
        if (marker == null)
            return;
        // UITK rotate: positive = clockwise (= Unity yaw). transform.rotation Z is CCW.
        marker.transform.rotation = Quaternion.Euler(0f, 0f, -angleDeg);
        marker.style.rotate = new Rotate(new Angle(angleDeg, AngleUnit.Degree));
    }

    static float NormalizeAngle(float a)
    {
        a %= 360f;
        if (a < 0f)
            a += 360f;
        if (a > 180f)
            a -= 360f;
        return a;
    }
}
