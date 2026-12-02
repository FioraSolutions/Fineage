using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Interlude CH3 SmallWnd vertical drag edge (StatusWnd, ShortcutWnd, BuffWnd, SkillTray).
/// Replaces later-chronicle Frame_DF_Ver strips; logs a concrete error when art is missing.
/// </summary>
public static class L2InterludeHudVerticalFrame
{
    public const string ColumnName = "InterludeHudVerticalColumn";
    public const string RailHostName = "InterludeHudVerticalRail";

    /// <summary>
    /// Horizontal skillbar drag edge: the same gold-capped window frame chrome the SmallWnd HUD
    /// windows carry, painted through <see cref="InterludeSmallWndLeftRail"/>.
    /// <para>
    /// The <b>vertical</b> skillbar is a different case and keeps the plate trio below. Its original
    /// is a single whole-panel image, <c>L2UI_CH3.ShortcutWnd.shortcut_backv</c> (46×504, extracted
    /// from <c>ShortcutWnd.ShortcutWndVertical</c>), not a composited edge — see
    /// <see cref="PaintColumn"/>. Rotating the shared rail inside the already-CSS-rotated column
    /// would cancel that rotation and lay the strip horizontally.
    /// </para>
    /// </summary>
    public const string TopResource = "Data/UI/Target/Interlude/Target_Interlude_SmallWnd_Back1";
    public const string CenterResource = InterludeHudWindowCatalog.SmallWndBack2;
    public const string BottomResource = InterludeHudWindowCatalog.SmallWndBack3Ex;

    /// <summary>Shortcut drag rail uses the same gold-capped frame chrome as the status plate.</summary>
    public const string DragRailResource = InterludeSmallWndLeftRail.ChromeTexturePath;

    public static bool PaintHostRail(VisualElement host, string context)
    {
        if (host == null)
        {
            Debug.LogError($"[InterludeHudFrame] Null host for the vertical rail on '{context}'.");
            return false;
        }

        GroupBox legacy = host.Q<GroupBox>(ColumnName);
        if (legacy != null)
            legacy.style.display = DisplayStyle.None;

        // The host's own width is the gutter: the rail fills the drag edge it is attached to. It is
        // often not laid out yet at this point (the skillbar builds its slots after this call), so a
        // zero width is not an error: the rail is attached anyway and the host's box tracker paints it
        // as soon as the width is known. Reading the box once and keeping that number is what left a
        // strip of uncovered panel between the rail and the plate.
        float width = host.resolvedStyle.width;
        if (float.IsNaN(width) || width <= 0f)
            width = host.style.width.value.value;

        return InterludeSmallWndLeftRail.Attach(host, 0f, width, context, ownsEdge: true) != null;
    }

    /// <summary>
    /// Paints a 3-piece vertical column (top/center/bottom) for the UXML shortcut column.
    /// <para>
    /// This column is not a frame gutter: <c>.interlude-hud-vertical-column-vertical</c> already
    /// rotates it 90° to become the vertical shortcut's horizontal top bar. Attaching
    /// <see cref="InterludeSmallWndLeftRail"/> inside it would add a second -90° turn and lay the
    /// strip flat, so this host keeps the authored plate trio
    /// (<c>SmallWnd_Back1</c> / <c>Back2</c> / <c>Back3_Ex</c>, 16×46 each) stamped 1:1.
    /// </para>
    /// </summary>
    public static void PaintColumn(GroupBox column, string context)
    {
        if (column == null || column.childCount < 3)
        {
            Debug.LogError(
                $"[InterludeHudFrame] Missing vertical frame column on '{context}'. " +
                "Expected GroupBox with 3 children (top/center/bottom).");
            return;
        }

        while (column.childCount > 3)
            column.RemoveAt(column.childCount - 1);

        StampSlice(column[0], TopResource, context);
        StampSlice(column[1], CenterResource, context);
        StampSlice(column[2], BottomResource, context);
    }

    static void StampSlice(VisualElement element, string resourcePath, string context)
    {
        if (element == null)
            return;

        Texture2D texture = Resources.Load<Texture2D>(resourcePath);
        if (texture == null)
        {
            Debug.LogError(
                $"[InterludeHudFrame] Missing texture path='{resourcePath}' context='{context}'. " +
                "Import from Interlude ref/l2-interlude-client (L2UI_CH3.SmallWnd).");
            return;
        }

        element.style.display = DisplayStyle.Flex;
        element.style.backgroundImage = new StyleBackground(texture);
        element.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
    }
}