/// <summary>Tracks open/close toggles for a single Options panel host (no duplicate opens).</summary>
public sealed class OptionsPanelOpenState
{
    public bool IsOpen { get; private set; }
    public int OpenCount { get; private set; }

    /// <returns>True when the panel should be shown after this call; false when it should be hidden.</returns>
    public bool Toggle()
    {
        if (IsOpen)
        {
            IsOpen = false;
            return false;
        }

        IsOpen = true;
        OpenCount++;
        return true;
    }

    public void MarkClosed()
    {
        IsOpen = false;
    }
}