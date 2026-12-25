using System;
using UnityEngine;
using UnityEngine.UIElements;

public partial class MenuWindow : L2Window
{
    void DockToBottomRight()
    {
        if (_windowEle == null)
            return;

        _windowEle.style.left = StyleKeyword.Null;
        _windowEle.style.top = StyleKeyword.Null;
        _windowEle.style.right = 0;
        _windowEle.style.bottom = 0;
        _windowEle.style.position = Position.Absolute;
    }

    void WireMenuButton(string buttonName, Action onClick)
    {
        Button btn = _windowEle.Q<Button>(buttonName);
        if (btn == null)
            return;
        btn.AddManipulator(new ButtonClickSoundManipulator(btn));
        btn.RegisterCallback<ClickEvent>(_ => onClick());
    }

    void AttachLeftFrameRail()
    {
        if (_windowEle == null)
            return;

        VisualElement rail = InterludeHudLeftFrameRail.PaintRootGutter(
            _windowEle, InterludeHudLeftFrameRail.MenuWndContext);
        if (rail == null)
        {
            Debug.LogError(
                "[MenuWnd] Failed to attach shared left frame rail (InterludeSmallWndLeftRail).");
        }
    }

    public static void WireButtonTooltips(VisualElement menuRoot)
    {
        if (menuRoot == null)
            return;

        for (int i = 0; i < ButtonTooltips.Length; i++)
        {
            Button btn = menuRoot.Q<Button>(ButtonTooltips[i].ButtonName);
            if (btn == null)
            {
                Debug.LogError("[MenuWnd] Missing button '" + ButtonTooltips[i].ButtonName + "' in MenuWindow.uxml.");
                continue;
            }

            btn.tooltip = ButtonTooltips[i].Tooltip;
            btn.AddManipulator(new TooltipManipulator(btn, ButtonTooltips[i].Tooltip));
        }
    }
}
