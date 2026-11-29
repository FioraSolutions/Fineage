using NUnit.Framework;

/// <summary>
/// Out-of-range cast: the first press makes the zone walk the hero to cast range (MoveState) and every further
/// press is silent. Halting the local pawn on those presses left the run animation on the spot while the server
/// kept moving the hero (playtest: "after the second press the character runs in place").
/// </summary>
public sealed class LocalCastStopApproachEditModeTests
{
    [SetUp]
    public void Reset() => LocalCastStop.OnCastResolved();

    [TearDown]
    public void Clear() => LocalCastStop.OnCastResolved();

    [Test]
    public void First_press_halts_a_standing_or_user_running_hero()
    {
        Assert.IsTrue(LocalCastStop.ShouldHaltOnPress(heroMoving: false));
        LocalCastStop.OnCastResolved();
        Assert.IsTrue(LocalCastStop.ShouldHaltOnPress(heroMoving: true));
    }

    [Test]
    public void Press_during_the_zone_walk_to_cast_range_does_not_halt()
    {
        Assert.IsTrue(LocalCastStop.ShouldHaltOnPress(heroMoving: false));
        LocalCastStop.OnServerMove();
        Assert.IsFalse(LocalCastStop.ShouldHaltOnPress(heroMoving: true));
        Assert.IsFalse(LocalCastStop.ShouldHaltOnPress(heroMoving: true));
    }

    [Test]
    public void Press_after_the_walk_ended_halts_again()
    {
        LocalCastStop.ShouldHaltOnPress(heroMoving: false);
        LocalCastStop.OnServerMove();
        Assert.IsTrue(LocalCastStop.ShouldHaltOnPress(heroMoving: false));
        Assert.IsTrue(LocalCastStop.ShouldHaltOnPress(heroMoving: true));
    }

    [Test]
    public void A_server_move_without_a_pending_cast_is_not_a_cast_approach()
    {
        LocalCastStop.OnServerMove();
        Assert.IsTrue(LocalCastStop.ShouldHaltOnPress(heroMoving: true));
    }

    [Test]
    public void Cast_start_or_player_move_ends_the_approach()
    {
        LocalCastStop.ShouldHaltOnPress(heroMoving: false);
        LocalCastStop.OnServerMove();
        LocalCastStop.OnCastResolved();
        Assert.IsTrue(LocalCastStop.ShouldHaltOnPress(heroMoving: true));
    }
}
