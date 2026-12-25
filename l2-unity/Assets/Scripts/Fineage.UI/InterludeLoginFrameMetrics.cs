using UnityEngine;

/// <summary>
/// Geometry of the status / error line inside the login frame (NCAuthWnd).
/// The retail frame is 256x108 with Login/Exit at y=72..95 (docs/ui-original/Login.json).
/// Fineage adds Remember me under the password edit and shifts Login/Exit down so the row breathes,
/// then grows the frame downward for a wrapped status line. The top edge and the edits stay put.
/// </summary>
public static class InterludeLoginFrameMetrics
{
    public const float FrameWidth = 256f;
    public const float BaseHeight = 125f;
    public const float ButtonsTop = 89f;
    public const float ButtonsBottom = 112f;
    public const float StatusTop = 116f;
    public const float StatusLeft = 14f;
    public const float StatusWidth = 228f;
    public const float StatusBottomPadding = 9f;
    public const float RememberLeft = 84f;
    public const float RememberTop = 66f;
    public const int SliceBorder = 5;

    /// <summary>Frame height for a status text of the given laid-out height. Zero or less means no message.</summary>
    public static float FrameHeight(float statusTextHeight)
    {
        if (float.IsNaN(statusTextHeight) || statusTextHeight <= 0f)
            return BaseHeight;
        float needed = StatusTop + Mathf.Ceil(statusTextHeight) + StatusBottomPadding;
        return Mathf.Max(BaseHeight, needed);
    }
}
