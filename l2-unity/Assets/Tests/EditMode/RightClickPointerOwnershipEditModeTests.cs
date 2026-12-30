using NUnit.Framework;

public sealed class RightClickPointerOwnershipEditModeTests
{
    [Test]
    public void Focus_loss_resets_world_ownership_and_orbit()
    {
        var state = new RightClickPointerOwnership();
        state.OnPressDown(blocksWorldPointer: false);
        state.TickWhileHeld(rightClickHeld: true, cameraMoving: true);

        Assert.AreEqual(RightClickPressOwner.World, state.Owner);
        Assert.IsTrue(state.TurnCamera);

        state.ResetOnFocusLoss();

        Assert.AreEqual(RightClickPressOwner.None, state.Owner);
        Assert.IsFalse(state.OrbitDrag);
        Assert.IsFalse(state.TurnCamera);
    }

    [Test]
    public void Focus_loss_resets_ui_ownership_without_orbit()
    {
        var state = new RightClickPointerOwnership();
        state.OnPressDown(blocksWorldPointer: true);

        Assert.AreEqual(RightClickPressOwner.Ui, state.Owner);
        Assert.IsFalse(state.TurnCamera);

        state.ResetOnFocusLoss();

        Assert.AreEqual(RightClickPressOwner.None, state.Owner);
        Assert.IsFalse(state.OrbitDrag);
        Assert.IsFalse(state.TurnCamera);
    }

    [Test]
    public void Ui_press_then_release_over_world_does_not_orbit_or_pov_reset()
    {
        var state = new RightClickPointerOwnership();
        state.OnPressDown(blocksWorldPointer: true);
        state.TickWhileHeld(rightClickHeld: true, cameraMoving: true);

        Assert.AreEqual(RightClickPressOwner.Ui, state.Owner);
        Assert.IsFalse(state.TurnCamera);
        Assert.IsFalse(state.ShouldResetPovOnRelease());

        state.OnRelease();
        Assert.AreEqual(RightClickPressOwner.None, state.Owner);
    }

    [Test]
    public void World_press_drag_over_ui_release_completes_without_ui_orbit_leak()
    {
        var state = new RightClickPointerOwnership();
        state.OnPressDown(blocksWorldPointer: false);
        state.TickWhileHeld(rightClickHeld: true, cameraMoving: true);

        Assert.IsTrue(state.TurnCamera);
        Assert.IsTrue(state.OrbitDrag);

        // Pointer moved over UI mid-drag: ownership stays World; orbit continues.
        state.TickWhileHeld(rightClickHeld: true, cameraMoving: true);
        Assert.AreEqual(RightClickPressOwner.World, state.Owner);
        Assert.IsTrue(state.TurnCamera);
        Assert.IsFalse(state.ShouldResetPovOnRelease());

        state.OnRelease();
        Assert.AreEqual(RightClickPressOwner.None, state.Owner);
        Assert.IsFalse(state.TurnCamera);
    }
}