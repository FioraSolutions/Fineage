using System;
using UnityEngine;
using UnityEngine.UIElements;

public abstract partial class L2PopupWindow : L2Window
{
    public override void OnlyHideWindow()
    {
        base.OnlyHideWindow();
    }

    public override void BringToFront()
    {
        _windowEle.BringToFront();
    }

    public override void SendToBack()
    {
        _windowEle.SendToBack();
    }

    public void ShowWindowToCenter()
    {
        ShowWindow();
        OnCenterScreen(_root);
    }

    public void ShowWindowToCenterAndBringToFront()
    {
        ShowWindow();
        OnCenterScreen(_root);
        _windowEle.BringToFront();
    }

    public void ReplaceWindow(VisualTreeAsset template)
    {
        try
        {
            _root.Remove(_windowEle);
            _windowEle.RemoveManipulator(_mouseOverDetection);
            UnRegisterClickWindowEvent(_windowEle, null);

            _windowEle = template.Instantiate()[0];
            _mouseOverDetection = new MouseOverDetectionManipulator(_windowEle);
            _windowEle.AddManipulator(_mouseOverDetection);

            DisableEventOnOver(_windowEle);
            RegisterClickWindowEvent(_windowEle, null);

            if (_isWindowHidden)
            {
                _mouseOverDetection.Disable();
            }

            _isReg = false;
            _root.Add(_windowEle);
        }
        catch (Exception)
        {
            // Debug.LogException(ex);
        }
    }

    public void RefreshOpacity(float opacity)
    {
        _windowEle.style.opacity = opacity;
    }

    protected VisualElement RegisterMinimizeToIcon(
        Button minimizeButton,
        string iconResourcePath,
        string tooltipText,
        string elementName = null,
        Vector2? defaultPosition = null)
    {
        var iconEle = new VisualElement
        {
            name = string.IsNullOrEmpty(elementName) ? GetType().Name + "Minimized" : elementName
        };
        iconEle.AddToClassList("minimized");
        iconEle.AddToClassList("il-native-minimized-icon");
        iconEle.style.position = Position.Absolute;
        iconEle.style.width = 32f;
        iconEle.style.height = 32f;
        iconEle.pickingMode = PickingMode.Position;

        Texture2D tex = L2UiResources.LoadTexture(iconResourcePath);
        if (tex != null)
        {
            iconEle.style.backgroundImage = new StyleBackground(tex);
            iconEle.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
        }
        else
        {
            Debug.LogError("[L2PopupWindow] Missing minimized icon texture '" + iconResourcePath + "' for " + GetType().Name + ".");
        }

        if (!string.IsNullOrEmpty(tooltipText))
            iconEle.AddManipulator(new TooltipManipulator(iconEle, tooltipText));

        return RegisterMinimizeToIcon(minimizeButton, iconEle, defaultPosition);
    }

    protected VisualElement RegisterMinimizeToIcon(
        Button minimizeButton,
        VisualElement minimizedElement,
        Vector2? defaultPosition = null)
    {
        if (minimizedElement == null)
            return null;

        if (_minimizedIconEle != null && _minimizedIconEle != minimizedElement)
            _minimizedIconEle.RemoveFromHierarchy();

        _minimizedIconEle = minimizedElement;
        _minimizedMouseOverManipulator = new MouseOverDetectionManipulator(_minimizedIconEle);
        _minimizedIconEle.AddManipulator(_minimizedMouseOverManipulator);
        _minimizedMouseOverManipulator.Disable();

        if (defaultPosition.HasValue)
        {
            _minimizedIconEle.style.left = new StyleLength(defaultPosition.Value.x);
            _minimizedIconEle.style.top = new StyleLength(defaultPosition.Value.y);
        }
        else
        {
            _minimizedIconEle.style.right = 8f;
            _minimizedIconEle.style.bottom = 52f;
        }

        _minimizedDragManipulator = new DragManipulator(_minimizedIconEle, _minimizedIconEle);
        _minimizedIconEle.AddManipulator(_minimizedDragManipulator);
        _minimizedIconEle.RegisterCallback<ClickEvent>(OnMinimizedIconClicked, TrickleDown.TrickleDown);

        if (_root != null && _minimizedIconEle.parent != _root)
            _root.Add(_minimizedIconEle);

        _minimizedIconEle.style.display = DisplayStyle.None;

        if (minimizeButton != null)
        {
            minimizeButton.AddManipulator(new ButtonClickSoundManipulator(minimizeButton));
            minimizeButton.clicked += MinimizeToIcon;
        }

        return _minimizedIconEle;
    }

    public void MinimizeToIcon()
    {
        if (_minimizedIconEle == null)
        {
            HideWindow();
            return;
        }

        _minimizedIconEle.style.display = DisplayStyle.Flex;
        _minimizedIconEle.BringToFront();
        _minimizedMouseOverManipulator?.Enable();
        HideWindow();
    }

    public void RestoreFromMinimizedIcon()
    {
        HideMinimizedIcon();
        ShowWindow();
    }

    protected void HideMinimizedIcon()
    {
        if (_minimizedIconEle == null)
            return;
        _minimizedIconEle.style.display = DisplayStyle.None;
        _minimizedMouseOverManipulator?.Disable();
    }

    void OnMinimizedIconClicked(ClickEvent evt)
    {
        if (_minimizedDragManipulator != null && _minimizedDragManipulator.dragged)
            return;

        AudioPacketServices.Audio?.PlayUISound(InterfaceWindowSounds.ButtonClickToken);
        RestoreFromMinimizedIcon();
    }
}
