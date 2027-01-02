using NUnit.Framework;

public sealed class LobbyCharSelectEntryPolicyEditModeTests
{
    [Test]
    public void Forest_overlay_when_char_select_visible_on_login_forest_camera()
    {
        Assert.IsTrue(LobbyCharSelectEntryPolicy.IsForestOverlayViolation(
            charSelectWindowVisible: true,
            forestLoginCameraActive: true));
        Assert.IsFalse(LobbyCharSelectEntryPolicy.IsForestOverlayViolation(
            charSelectWindowVisible: true,
            forestLoginCameraActive: false));
        Assert.IsFalse(LobbyCharSelectEntryPolicy.IsForestOverlayViolation(
            charSelectWindowVisible: false,
            forestLoginCameraActive: true));
    }

    [Test]
    public void Defer_reveal_mirrors_roster_hall_defer_policy()
    {
        Assert.IsTrue(LobbyCharSelectEntryPolicy.ShouldDeferCharSelectReveal(
            deferHallCameraForRoster: true));
        Assert.IsFalse(LobbyCharSelectEntryPolicy.ShouldDeferCharSelectReveal(
            deferHallCameraForRoster: false));
    }
}