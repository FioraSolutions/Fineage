/// <summary>EditMode / development instrumentation for CL-4b (#2758). No-op in release builds.</summary>
public static class ZoneWireGenerationGateApplyProbe
{
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    static int _entityDeltaApplies;
    static int _presenceRefreshApplies;
#endif

    public static int EntityDeltaApplies
    {
        get
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            return _entityDeltaApplies;
#else
            return 0;
#endif
        }
    }

    public static int PresenceRefreshApplies
    {
        get
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            return _presenceRefreshApplies;
#else
            return 0;
#endif
        }
    }

    public static void Reset()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        _entityDeltaApplies = 0;
        _presenceRefreshApplies = 0;
#endif
    }

    internal static void NoteEntityDeltaApplied()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        _entityDeltaApplies++;
#endif
    }

    internal static void NotePresenceRefreshApplied()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        _presenceRefreshApplies++;
#endif
    }
}