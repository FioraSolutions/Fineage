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

            string tooltip = ResolveMenuTooltip(ButtonTooltips[i].TooltipKey);
            btn.tooltip = tooltip;
            if (btn.userData is TooltipManipulator existing)
                existing.SetText(tooltip);
            else
            {
                var manipulator = new TooltipManipulator(btn, tooltip);
                btn.userData = manipulator;
                btn.AddManipulator(manipulator);
            }
        }
    }

    void EnsureMenuLocaleHook()
    {
        if (_menuLocaleHookInstalled)
            return;
        _menuLocaleHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLocaleChangedForMenuWindow;
        _windowEle?.RegisterCallback<DetachFromPanelEvent>(_ =>
        {
            FineageLocalization.LanguageChanged -= OnLocaleChangedForMenuWindow;
            _menuLocaleHookInstalled = false;
        });
    }

    void OnLocaleChangedForMenuWindow()
    {
        if (_windowEle == null || _windowEle.panel == null)
            return;
        WireButtonTooltips(_windowEle);
    }

    static string ResolveMenuTooltip(string key)
    {
        string value = L10n.Get(key);
        if (string.IsNullOrEmpty(value) || value == key)
        {
            Debug.LogError("[MenuWnd] missing UI localization key \"" + key + "\" for menu tooltip.");
            return string.Empty;
        }

        return value;
    }
}
