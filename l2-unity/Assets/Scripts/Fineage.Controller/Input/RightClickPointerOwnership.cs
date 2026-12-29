/// <summary>
/// Press-ownership and orbit-drag state for RMB camera control (#3019).
/// Pure decision logic shared by <see cref="InputManager"/> and EditMode tests.
/// </summary>
public sealed class RightClickPointerOwnership
{
    public RightClickPressOwner Owner { get; private set; }
    public bool OrbitDrag { get; private set; }
    public bool TurnCamera { get; private set; }

    public void OnPressDown(bool blocksWorldPointer)
    {
        Owner = blocksWorldPointer ? RightClickPressOwner.Ui : RightClickPressOwner.World;
        if (Owner == RightClickPressOwner.World)
            OrbitDrag = false;
    }

    public void TickWhileHeld(bool rightClickHeld, bool cameraMoving)
    {
        if (Owner != RightClickPressOwner.World)
        {
            TurnCamera = false;
            return;
        }

        if (rightClickHeld && cameraMoving)
        {
            OrbitDrag = true;
            TurnCamera = true;
        }
    }

    public bool ShouldResetPovOnRelease() =>
        Owner == RightClickPressOwner.World && !OrbitDrag;

    public void OnRelease()
    {
        TurnCamera = false;
        Owner = RightClickPressOwner.None;
        OrbitDrag = false;
    }

    public void ResetOnFocusLoss()
    {
        TurnCamera = false;
        Owner = RightClickPressOwner.None;
        OrbitDrag = false;
    }
}