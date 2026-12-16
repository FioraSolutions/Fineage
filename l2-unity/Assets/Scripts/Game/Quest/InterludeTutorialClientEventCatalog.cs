using System;
using System.Collections.Generic;

/// <summary>
/// Interlude Q255 client-event ids → detector kind (retail semantics from tutorial HTML pages).
/// </summary>
public static class InterludeTutorialClientEventCatalog
{
    public const int PlayerMovedId = 1;
    public const int CameraRotatedId = 2;
    public const int PovInitializedId = 8;
    public const int SatDownId = 800000;
    public const int ItemPickedUpId = 1048576;

    static readonly Dictionary<int, InterludeTutorialClientEventTrigger> Map = new()
    {
        { PlayerMovedId, InterludeTutorialClientEventTrigger.PlayerMoved },
        { CameraRotatedId, InterludeTutorialClientEventTrigger.CameraRotated },
        { PovInitializedId, InterludeTutorialClientEventTrigger.PovInitialized },
        { SatDownId, InterludeTutorialClientEventTrigger.SatDown },
        { ItemPickedUpId, InterludeTutorialClientEventTrigger.ItemPickedUp },
    };

    public static InterludeTutorialClientEventTrigger ResolveTrigger(int eventId)
    {
        if (Map.TryGetValue(eventId, out InterludeTutorialClientEventTrigger trigger))
            return trigger;
        throw new InvalidOperationException(
            "[Tutorial] Unknown tutorial client event id=" + eventId
            + "; add it to " + nameof(InterludeTutorialClientEventCatalog) + " after confirming Interlude retail.");
    }
}