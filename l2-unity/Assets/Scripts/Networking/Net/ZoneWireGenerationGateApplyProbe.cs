/// <summary>EditMode / decoder table tests for CL-4b (#2758).</summary>
public static class ZoneWireGenerationGateApplyProbe
{
    public static int EntityDeltaApplies { get; private set; }
    public static int PresenceRefreshApplies { get; private set; }

    public static void Reset()
    {
        EntityDeltaApplies = 0;
        PresenceRefreshApplies = 0;
    }

    internal static void NoteEntityDeltaApplied() => EntityDeltaApplies++;

    internal static void NotePresenceRefreshApplied() => PresenceRefreshApplies++;
}