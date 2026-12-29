/// <summary>
/// Pure perf-overlay toggle chord: <c>Ctrl+Alt+F11</c> only (#3031 / hotbar F11 slot).
/// Plain F11, Ctrl+F11, and Shift+F11 must not toggle.
/// </summary>
public static class FineagePerfOverlayToggleHotkey
{
    public static bool ShouldToggleOverlayThisFrame(
        bool f11PressedThisFrame,
        bool ctrlHeld,
        bool altHeld,
        bool shiftHeld)
    {
        if (!f11PressedThisFrame)
            return false;

        return ctrlHeld && altHeld;
    }
}