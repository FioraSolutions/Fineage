using UnityEngine.UIElements;

public abstract partial class AbstractSkillbar
{
    protected void PaintInterludeHudChrome()
    {
        bool vertical = _windowEle?.ClassListContains("skillbar-vertical") == true;
        if (!vertical && _windowEle?.ClassListContains("skillbar-horizontal") == true)
            InterludeHudLeftFrameRail.ApplyShortcutWndHorizontalRootLayout(_windowEle);

        // Each edge is painted by exactly one mechanism, chosen by which original it mirrors.
        // The vertical shortcut is a whole-panel image in the xdat (ShortcutWndVertical, backTex
        // L2UI_CH3.ShortcutWnd.shortcut_backv); its UXML column is the authored top bar, so it keeps
        // the plate trio. The horizontal shortcut has no gold-capped edge of its own in the original,
        // so its drag gutter takes the same measured rail as the XDAT SmallWnd windows.
        VisualElement drag = _windowEle?.Q<VisualElement>("DragArea");
        if (drag != null)
        {
            GroupBox rotatedColumn = _windowEle.Q<GroupBox>(L2InterludeHudVerticalFrame.ColumnName);
            bool rotated = rotatedColumn != null
                && rotatedColumn.ClassListContains("interlude-hud-vertical-column-vertical");
            if (rotated)
            {
                L2InterludeHudVerticalFrame.PaintColumn(rotatedColumn, GetType().Name);
            }
            else
            {
                // The rail fills the whole drag gutter, so it is the only painter here; stamping a
                // second plate tile onto the same host would just be overpainted by it.
                InterludeHudLeftFrameRail.PaintEdgeHost(drag, GetType().Name);
            }
        }

        VisualElement inner = _windowEle?.Q<VisualElement>("InnerContainer");
        L2InterludeHudSkinPipeline.PaintSkillbarPanel(inner, vertical, GetType().Name);

        L2InterludeHudSkinPipeline.ValidateTextures(
            InterludeHudWindowCatalog.ShortcutWnd,
            GetType().Name);
    }
}