/// <summary>Runtime overlay visibility (hotkey / env bootstrap).</summary>
public sealed class FineagePerfOverlayToggle
{
    bool _visible;

    public bool Visible
    {
        get => _visible;
        set => _visible = value;
    }

    public void Toggle() => _visible = !_visible;
}