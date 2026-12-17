using System;
using UnityEngine.UIElements;

/// <summary>
/// Shared lobby UI wiring for CharacterRotateWindow controls (char create today; char select when present).
/// All rotate/zoom input goes through <see cref="LobbyPawnViewManipulator"/> — not a parallel controller.
/// </summary>
public static class LobbyPawnRotateZoomButtonBindings
{
    public const string TurnLeftButtonName = "TurnLeftButton";
    public const string TurnRightButtonName = "TurnRightButton";
    public const string ZoomButtonName = "ZoomButton";
    public const string ZoomToggleClass = "toggle";

    public static void Bind(VisualElement rotateWindow, LobbyPawnViewManipulator pawnView, Button zoomButton)
    {
        if (rotateWindow == null)
            throw new ArgumentNullException(nameof(rotateWindow));
        if (pawnView == null)
            throw new ArgumentNullException(nameof(pawnView));
        if (zoomButton == null)
            throw new ArgumentNullException(nameof(zoomButton));

        Button turnLeft = rotateWindow.Q<Button>(TurnLeftButtonName);
        Button turnRight = rotateWindow.Q<Button>(TurnRightButtonName);
        Button zoom = rotateWindow.Q<Button>(ZoomButtonName);
        if (turnLeft == null || turnRight == null || zoom == null)
        {
            throw new InvalidOperationException(
                "[LobbyPawnRotateZoomButtonBindings] expected " + TurnLeftButtonName + ", "
                + TurnRightButtonName + ", and " + ZoomButtonName + " under CharacterRotateWindow.");
        }

        turnLeft.AddManipulator(new ButtonClickSoundManipulator(turnLeft));
        turnRight.AddManipulator(new ButtonClickSoundManipulator(turnRight));
        zoom.AddManipulator(new ButtonClickSoundManipulator(zoom));

        turnLeft.RegisterCallback<PointerDownEvent>(_ => pawnView.BeginRotateRight(rotateRight: false), TrickleDown.TrickleDown);
        turnRight.RegisterCallback<PointerDownEvent>(_ => pawnView.BeginRotateRight(rotateRight: true), TrickleDown.TrickleDown);
        turnLeft.RegisterCallback<PointerUpEvent>(_ => pawnView.EndRotate());
        turnRight.RegisterCallback<PointerUpEvent>(_ => pawnView.EndRotate());

        zoom.RegisterCallback<ClickEvent>(_ =>
        {
            pawnView.ToggleDetailZoom();
            SyncZoomToggleClass(zoomButton, pawnView.IsDetailZoomed);
        });
    }

    public static void SyncZoomToggleClass(Button zoomButton, bool detailZoomed)
    {
        if (detailZoomed)
            zoomButton.AddToClassList(ZoomToggleClass);
        else
            zoomButton.RemoveFromClassList(ZoomToggleClass);
    }
}