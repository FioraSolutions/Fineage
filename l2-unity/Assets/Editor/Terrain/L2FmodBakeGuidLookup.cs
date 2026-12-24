#if UNITY_EDITOR
using FMODUnity;

/// <summary>
/// FMOD 2.02 does not call <see cref="EventManager.Startup"/> in <c>-batchmode</c>; register
/// <see cref="EventReference.GuidLookupDelegate"/> from the Editor cache before ambient preflight/bake.
/// </summary>
public static class L2FmodBakeGuidLookup
{
    public static void EnsureRegistered()
    {
        if (EventReference.GuidLookupDelegate != null)
            return;

        EventReference.GuidLookupDelegate = path =>
        {
            EditorEventRef editorEvent = EventManager.EventFromPath(path);
            return editorEvent != null ? editorEvent.Guid : new FMOD.GUID();
        };
    }
}
#endif