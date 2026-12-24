#if UNITY_EDITOR
using FMODUnity;

/// <summary>
/// Resolves FMOD event GUIDs from the Editor <see cref="EventReference.GuidLookupDelegate"/> / EventManager
/// cache without Play Mode <see cref="RuntimeManager"/>.
/// </summary>
public static class L2FmodBakeEventResolver
{
    public static bool TryPathToEventReference(string path, out EventReference eventReference, out string error)
    {
        eventReference = default;
        if (string.IsNullOrWhiteSpace(path))
        {
            error = "empty FMOD event path";
            return false;
        }

        if (EventReference.GuidLookupDelegate == null)
        {
            error = "FMOD EventReference.GuidLookupDelegate is not registered (Editor FMOD cache not loaded)";
            return false;
        }

        FMOD.GUID guid = EventReference.GuidLookupDelegate(path);
        if (guid.IsNull)
        {
            error = "FMOD Editor cache has no event for path: " + path;
            return false;
        }

        eventReference = new EventReference { Path = path, Guid = guid };
        error = null;
        return true;
    }

    /// <summary>Returns null when every ambient actor event resolves; otherwise the first error message.</summary>
    public static string ValidateAmbientEventsForT3d(string t3dAbsolutePath)
    {
        foreach (AmbientSound sound in L2T3DInfoParser.ParseAmbientSounds(t3dAbsolutePath))
        {
            string eventPath = L2AmbientSoundFmodPaths.EventPathFromUeAmbientName(sound.ambientSoundName);
            if (!TryPathToEventReference(eventPath, out _, out string error))
                return error;
        }

        return null;
    }
}
#endif