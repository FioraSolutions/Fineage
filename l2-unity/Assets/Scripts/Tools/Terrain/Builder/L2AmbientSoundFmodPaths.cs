#if UNITY_EDITOR
using System;

/// <summary>Maps UE AmbientSound property tokens to FMOD Studio event paths (no RuntimeManager).</summary>
public static class L2AmbientSoundFmodPaths
{
    /// <summary>
    /// UE <c>AmbSound.Insect_Night.in_cricket_03</c> → <c>event:/AmbSound/Insect_Night/in_cricket_03</c>.
    /// </summary>
    public static string EventPathFromUeAmbientName(string ambientSoundName)
    {
        if (string.IsNullOrWhiteSpace(ambientSoundName))
            throw new ArgumentException("ambient sound name is empty");

        string[] parts = ambientSoundName.Split('.');
        if (parts.Length < 3)
        {
            throw new ArgumentException(
                "ambient sound name must be Package.Group.EventName, got '" + ambientSoundName + "'");
        }

        return "event:/AmbSound/" + parts[0] + "/" + parts[2];
    }
}
#endif