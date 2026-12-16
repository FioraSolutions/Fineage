/// <summary>
/// Retail tutorial client detectors (Mobius Q255 arms ids; engine checks input).
/// See <c>docs/interlude-ref/tutorial-start-flow.md</c> and backend <c>docs/newbie-tutorial.md</c>.
/// </summary>
public enum InterludeTutorialClientEventTrigger
{
    PlayerMoved = 1,
    CameraRotated = 2,
    PovInitialized = 3,
    SatDown = 4,
    ItemPickedUp = 5,
}