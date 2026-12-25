using System;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Single entry for Interlude HUD panels that carry the shared left frame rail
/// (<see cref="InterludeSmallWndLeftRail"/>). XDAT windows receive it from
/// <see cref="InterludeWindowLayout"/>; UXML-only hosts call the helpers here.
/// </summary>
public static class InterludeHudLeftFrameRail
{
    /// <summary>
    /// All Interlude XDAT SmallWnd HUD windows (<c>unk114 == 1</c> in <c>interface.xdat</c>)
    /// that receive the shared 12 px left frame rail on the window root
    /// (both root-gutter and inset-body windows). Layout-built windows get it via
    /// <see cref="InterludeWindowLayout"/>; StatusWnd is native UXML and paints the same rail
    /// itself through <see cref="PaintRootGutter"/>.
    /// </summary>
    public static readonly string[] XdatWindowsWithRootGutter =
    {
        "StatusWnd",
        "AbnormalStatusWnd",
        "TargetStatusWnd",
        "PartyWnd",
        "PartyWndCompact",
        "PetStatusWnd",
        "SummonedStatusWnd",
    };

    /// <summary>
    /// UXML HUD hosts that are not full xdat layouts but still use the same 12 px frame gutter.
    /// </summary>
    public const string MenuWndContext = "MenuWnd";
    /// <summary>Interlude MenuWnd width from docs/ui-original/MenuWnd.json (12 rail + 16 + 129 + 16 = 173 px).</summary>
    public const float MenuWndWidthPx = 173f;
    /// <summary>Interlude MenuWnd height from docs/ui-original/MenuWnd.json.</summary>
    public const float MenuWndHeightPx = 46f;
    /// <summary>Pre-migration MenuWnd width used for one-time Skillbar dock PlayerPrefs migration.</summary>
    public const float LegacyMenuDockWidthPx = 165f;

    /// <summary>Retail Interlude <c>ShortcutWndHorizontal</c> total width in <c>interface.xdat</c>.</summary>
    public const float ShortcutWndHorizontalWidthPx = 504f;

    /// <summary>Retail Interlude <c>ShortcutWndHorizontal</c> total height in <c>interface.xdat</c>.</summary>
    public const float ShortcutWndHorizontalHeightPx = 46f;

    /// <summary>Retail Interlude <c>ShortcutWndVertical</c> total width in <c>interface.xdat</c>.</summary>
    public const float ShortcutWndVerticalWidthPx = 46f;

    /// <summary>Retail Interlude <c>ShortcutWndVertical</c> total height in <c>interface.xdat</c>.</summary>
    public const float ShortcutWndVerticalHeightPx = 504f;

    /// <summary>Retail Interlude <c>ShortcutWndHorizontal</c> arrow/page column width abutting the 12 px rail.</summary>
    public const float ShortcutWndArrowColumnWidthPx = 18f;

    /// <summary>Left padding before <c>Shortcut1</c> so <c>12 + 18 + 2 = 32 px</c> matches <c>Shortcut1.x = 32</c>.</summary>
    public const float ShortcutWndSlotLeftPaddingPx = 2f;

    /// <summary>Retail Interlude <c>ShortcutWndHorizontal.Shortcut1</c> X offset in <c>interface.xdat</c>.</summary>
    public const float ShortcutWndFirstSlotXPx = 32f;

    /// <summary>
    /// Applies retail <c>ShortcutWndHorizontal</c> root metrics to <c>SkillBar1</c>.
    /// USS rules on <c>.skillbar-horizontal</c> resolve only after a panel is attached; runtime and
    /// EditMode UXML harnesses set inline metrics here (same mechanism as
    /// <see cref="InterludeWindowLayout"/> for XDAT windows).
    /// </summary>
    public static void ApplyShortcutWndHorizontalRootLayout(VisualElement barRoot)
    {
        if (barRoot == null)
        {
            Debug.LogError(
                "[InterludeHudLeftFrameRail] Cannot apply ShortcutWndHorizontal root layout: barRoot is null.");
            return;
        }

        if (!barRoot.ClassListContains("skillbar-horizontal"))
        {
            Debug.LogError(
                "[InterludeHudLeftFrameRail] Cannot apply ShortcutWndHorizontal root layout on '" +
                barRoot.name + "': missing skillbar-horizontal class.");
            return;
        }

        barRoot.style.flexGrow = 0;
        barRoot.style.flexShrink = 0;
        barRoot.style.width = ShortcutWndHorizontalWidthPx;
        barRoot.style.minWidth = ShortcutWndHorizontalWidthPx;
        barRoot.style.height = ShortcutWndHorizontalHeightPx;
    }

    /// <summary>
    /// Applies retail <c>ShortcutWndVertical</c> root metrics (46×504) to <c>SkillBar1</c>.
    /// </summary>
    public static void ApplyShortcutWndVerticalRootLayout(VisualElement barRoot)
    {
        if (barRoot == null)
        {
            Debug.LogError(
                "[InterludeHudLeftFrameRail] Cannot apply ShortcutWndVertical root layout: barRoot is null.");
            return;
        }

        if (!barRoot.ClassListContains("skillbar-vertical"))
        {
            Debug.LogError(
                "[InterludeHudLeftFrameRail] Cannot apply ShortcutWndVertical root layout on '" +
                barRoot.name + "': missing skillbar-vertical class.");
            return;
        }

        barRoot.style.flexGrow = 0;
        barRoot.style.flexShrink = 0;
        barRoot.style.width = ShortcutWndVerticalWidthPx;
        barRoot.style.height = ShortcutWndVerticalHeightPx;
        barRoot.style.minHeight = ShortcutWndVerticalHeightPx;
    }

    /// <summary>
    /// Paints the standard 12 px root gutter rail for hosts whose left edge is the window edge
    /// (status, buff tray, bottom-right menu). Logs an error if the host or frame textures are missing.
    /// </summary>
    public static VisualElement PaintRootGutter(VisualElement root, string context)
    {
        if (root == null)
        {
            Debug.LogError("[InterludeHudLeftFrameRail] Null root host when painting left rail for '" + context + "'.");
            return null;
        }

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

    /// <summary>
    /// Paints the horizontal 12 px top rail on a vertical shortcut bar drag header (46×12).
    /// </summary>
    public static bool PaintTopEdgeHost(VisualElement host, string context)
    {
        if (host == null)
        {
            Debug.LogError("[InterludeHudLeftFrameRail] Null host when painting top rail for '" + context + "'.");
            return false;
        }

        return InterludeSmallWndLeftRail.AttachTopRail(
            host,
            ShortcutWndVerticalWidthPx,
            InterludeSmallWndLeftRail.StandardGutterWidthPx,
            context) != null;
    }

    /// <summary>
    /// Attaches a <see cref="DragManipulator"/> so dragging the left frame handle moves
    /// <paramref name="windowRoot"/> cleanly without interfering with child <see cref="Button"/> clicks.
    /// Logs a concrete error if either element is missing.
    /// </summary>
    public static DragManipulator WireDragHandle(
        VisualElement handle,
        VisualElement windowRoot,
        string context,
        Action onDragEnded = null)
    {
        if (handle == null || windowRoot == null)
        {
            Debug.LogError(
                "[InterludeHudLeftFrameRail] Cannot wire drag handle for '" + context +
                "': handle=" + (handle != null ? handle.name : "<null>") +
                ", windowRoot=" + (windowRoot != null ? windowRoot.name : "<null>") + ".");
            return null;
        }

        DragManipulator manipulator = new DragManipulator(handle, windowRoot, onDragEnded);
        handle.AddManipulator(manipulator);
        return manipulator;
    }
}
