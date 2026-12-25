using System;
using UnityEngine;
using UnityEngine.UIElements;

public abstract partial class L2PopupWindow : L2Window
{
    protected VisualElement _minimizedIconEle;
    protected MouseOverDetectionManipulator _minimizedMouseOverManipulator;
    protected DragManipulator _minimizedDragManipulator;

    public bool IsMinimized =>
        _minimizedIconEle != null && _minimizedIconEle.style.display == DisplayStyle.Flex;

    public VisualElement MinimizedIconElement => _minimizedIconEle;
}
