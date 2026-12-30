using System;
using UnityEngine;
using UnityEngine.UIElements;

public partial class DragManipulator : PointerManipulator
{
    readonly VisualElement _root;
    readonly Action _onDragEnded;
    readonly Action _onDragStarted;
    Vector2 _startMousePosition;
    Vector2 _startPosition;
    public bool dragged;








}
