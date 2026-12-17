using UnityEngine.UIElements;

/// <summary>
/// Single entry for Interlude HUD panels that carry the shared left frame rail
/// (<see cref="InterludeSmallWndLeftRail"/>). XDAT windows receive it from
/// <see cref="InterludeWindowLayout"/>; UXML-only hosts call the helpers here.
/// </summary>
public static class InterludeHudLeftFrameRail
{
    /// <summary>
    /// XDAT HUD windows that receive the shared rail on the window root via
    /// <see cref="InterludeWindowLayout"/> (root gutter and inset-plate windows such as
    /// <c>TargetStatusWnd</c>, where <c>PaintInsetBodyRails</c> paints once on the root).
    /// </summary>
    public static readonly string[] XdatWindowsWithRootGutter =
    {
        "StatusWnd",
        "AbnormalStatusWnd",
        "TargetStatusWnd",
    };

    /// <summary>
    /// UXML HUD hosts that are not full xdat layouts but still use the same 12 px frame gutter.
    /// </summary>
    public const string MenuWndContext = "MenuWnd";

    /// <summary>
    /// Paints the standard root gutter rail for hosts whose left edge is the window edge
    /// (status, buff tray, bottom-right menu).
    /// </summary>
    public static VisualElement PaintRootGutter(VisualElement root, string context)
    {
        return InterludeSmallWndLeftRail.Attach(
            root,
            0f,
            InterludeSmallWndLeftRail.StandardGutterWidthPx,
            context,
            ownsEdge: false);
    }

    /// <summary>
    /// Paints the rail on a UXML drag column whose width is the gutter (horizontal shortcut bar).
    /// </summary>
    public static bool PaintEdgeHost(VisualElement host, string context) =>
        L2InterludeHudVerticalFrame.PaintHostRail(host, context);
}