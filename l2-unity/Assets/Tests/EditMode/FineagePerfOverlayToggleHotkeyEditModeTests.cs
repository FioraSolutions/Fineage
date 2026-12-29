using NUnit.Framework;

public sealed class FineagePerfOverlayToggleHotkeyEditModeTests
{
    [Test]
    public void Plain_F11_does_not_toggle()
    {
        Assert.IsFalse(FineagePerfOverlayToggleHotkey.ShouldToggleOverlayThisFrame(
            f11PressedThisFrame: true, ctrlHeld: false, altHeld: false, shiftHeld: false));
    }

    [Test]
    public void Ctrl_F11_does_not_toggle()
    {
        Assert.IsFalse(FineagePerfOverlayToggleHotkey.ShouldToggleOverlayThisFrame(
            true, ctrlHeld: true, altHeld: false, shiftHeld: false));
    }

    [Test]
    public void Shift_F11_does_not_toggle()
    {
        Assert.IsFalse(FineagePerfOverlayToggleHotkey.ShouldToggleOverlayThisFrame(
            true, ctrlHeld: false, altHeld: false, shiftHeld: true));
    }

    [Test]
    public void Ctrl_Alt_F11_toggles()
    {
        Assert.IsTrue(FineagePerfOverlayToggleHotkey.ShouldToggleOverlayThisFrame(
            true, ctrlHeld: true, altHeld: true, shiftHeld: false));
    }
}