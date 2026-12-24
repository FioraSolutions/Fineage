#if UNITY_EDITOR
using System.Collections.Generic;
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

    /// <summary>Returns null when every ambient actor event resolves; otherwise a combined error message.</summary>
    public static string ValidateAmbientEventsForT3d(string t3dAbsolutePath)
    {
        var missing = new List<string>();
        foreach (AmbientSound sound in L2T3DInfoParser.ParseAmbientSounds(t3dAbsolutePath))
        {
            string eventPath;
            try
            {
                eventPath = L2AmbientSoundFmodPaths.EventPathFromUeAmbientName(sound.ambientSoundName);
            }
            catch (System.Exception ex)
            {
                missing.Add(sound.ambientSoundName + ": " + ex.Message);
                continue;
            }

            if (!TryPathToEventReference(eventPath, out _, out string error))
                missing.Add(eventPath + ": " + error);
        }

        if (missing.Count == 0)
            return null;
        return "missing or invalid FMOD ambient events (" + missing.Count + "): " + string.Join("; ", missing);
    }
}
#endif