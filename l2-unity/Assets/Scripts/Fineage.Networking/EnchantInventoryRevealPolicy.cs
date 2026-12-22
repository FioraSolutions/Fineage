/// <summary>
/// Holds bag UI refresh until the ItemEnchantWnd result animation finishes so InventoryUpdate
/// does not spoil success/break before the client clip ends (Interlude timing).
/// </summary>
public static class EnchantInventoryRevealPolicy
{
    static bool _active;
    static bool _pendingPublish;

    public static bool ShouldDeferPublish => _active;

    public static void BeginRoll()
    {
        _active = true;
        _pendingPublish = false;
    }

    public static void NoteDeferredPublish()
    {
        if (_active)
            _pendingPublish = true;
    }

    public static void EndRoll()
    {
        _active = false;
    }

    public static bool ConsumePendingPublish()
    {
        if (!_pendingPublish)
            return false;
        _pendingPublish = false;
        return true;
    }
}