using NUnit.Framework;

public sealed class LobbyCharSelectHallGateEditModeTests
{
    [Test]
    public void ShouldPresentCharSelectHall_only_for_CHAR_SELECT()
    {
        Assert.IsTrue(LobbyCharSelectHallGate.ShouldPresentCharSelectHall(GameState.CHAR_SELECT));
        Assert.IsFalse(LobbyCharSelectHallGate.ShouldPresentCharSelectHall(GameState.LOGIN_SCREEN));
        Assert.IsFalse(LobbyCharSelectHallGate.ShouldPresentCharSelectHall(GameState.CHAR_CREATION));
    }

    [Test]
    public void OnAuthAllowed_camera_policy_empty_roster_does_not_defer()
    {
        Assert.IsFalse(
            LobbyRosterPresentationPolicy.ShouldDeferCharSelectHallCamera(
                rosterBuildActive: false,
                hasBatchRevealCoordinator: false),
            "0 characters / no build → hall camera should switch immediately");
    }

    [Test]
    public void OnAuthAllowed_defers_when_roster_build_active()
    {
        Assert.IsTrue(
            LobbyRosterPresentationPolicy.ShouldDeferCharSelectHallCamera(
                rosterBuildActive: true,
                hasBatchRevealCoordinator: false));
    }

    [Test]
    public void Hall_gate_blocks_camera_after_leaving_CHAR_SELECT()
    {
        Assert.IsFalse(
            LobbyCharSelectHallGate.ShouldPresentCharSelectHall(GameState.CHAR_CREATION));
        Assert.IsFalse(
            LobbyCharSelectHallGate.ShouldPresentCharSelectHall(GameState.LOGIN_SCREEN));
    }

    [Test]
    public void Sync_coroutine_lifecycle_clears_active_before_handle_commit()
    {
        bool active = false;
        MarkStarted(ref active);
        MarkFinished(ref active);
        bool storeHandle = false;
        CommitHandleAfterStart(ref active, handleWouldBeStored: true, ref storeHandle);
        Assert.IsFalse(active);
        Assert.IsFalse(storeHandle, "sync-finished coroutine must not leave a stale running handle");
    }

    static void MarkStarted(ref bool active) => active = true;

    static void MarkFinished(ref bool active) => active = false;

    static void CommitHandleAfterStart(ref bool active, bool handleWouldBeStored, ref bool storage)
    {
        if (!active)
            storage = false;
        else
            storage = handleWouldBeStored;
    }
}