using UnityEngine.UIElements;

public abstract partial class AbstractSkillbar
{
    protected void PaintInterludeHudChrome()
    {
        bool vertical = _windowEle?.ClassListContains("skillbar-vertical") == true;
        if (vertical)
        {
            InterludeHudLeftFrameRail.ApplyShortcutWndVerticalRootLayout(_windowEle);
        }
        else if (_windowEle?.ClassListContains("skillbar-horizontal") == true)
        {
            InterludeHudLeftFrameRail.ApplyShortcutWndHorizontalRootLayout(_windowEle);
        }

        VisualElement drag = _windowEle?.Q<VisualElement>("DragArea");
        if (drag != null)
        {
            if (vertical)
            {
                InterludeHudLeftFrameRail.PaintTopEdgeHost(drag, GetType().Name);
            }
            else
            {
                InterludeHudLeftFrameRail.PaintEdgeHost(drag, GetType().Name);
            }
        }

        L2InterludeHudSkinPipeline.ValidateTextures(
            InterludeHudWindowCatalog.ShortcutWnd,
            GetType().Name);
    }
}
