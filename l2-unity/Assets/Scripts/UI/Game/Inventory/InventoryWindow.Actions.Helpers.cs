using UnityEngine;
using UnityEngine.UIElements;

public partial class InventoryWindow : L2PopupWindow
{
    private void CreateMinimizedWindow()
    {
        Button minimizeWindowButton = (Button)_windowEle.Q<Button>(InterludeWindowTitleChrome.MinimizeButtonName);
        _minimizedInventoryBtn = _minimizedTemplate.Instantiate()[0];
        RegisterMinimizeToIcon(
            minimizeWindowButton,
            _minimizedInventoryBtn,
            new Vector2(Screen.width / 2f, Screen.height / 2f));
    }
}
