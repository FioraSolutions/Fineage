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
}