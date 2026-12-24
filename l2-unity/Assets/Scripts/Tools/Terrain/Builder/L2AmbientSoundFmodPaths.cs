#if UNITY_EDITOR
using System;

/// <summary>Maps UE AmbientSound property tokens to FMOD Studio event paths (no RuntimeManager).</summary>
public static class L2AmbientSoundFmodPaths
{
    /// <summary>
    /// UE t3d tokens are <c>AmbSound.&lt;group&gt;.&lt;event&gt;</c> (e.g.
    /// <c>AmbSound.Stream.stream_medium_04</c>). Committed <c>*_AmbientSounds.prefab</c>
    /// files use <c>event:/AmbSound/AmbSound/&lt;event&gt;</c> (middle segment is the package
    /// name <c>AmbSound</c>, not the UE group) — same mapping as the legacy builder.
    /// </summary>
    public static string EventPathFromUeAmbientName(string ambientSoundName)
    {
        if (string.IsNullOrWhiteSpace(ambientSoundName))
            throw new ArgumentException("ambient sound name is empty");

        string[] parts = ambientSoundName.Split('.');
        if (parts.Length < 3)
        {
            throw new ArgumentException(
                "ambient sound name must be AmbSound.Group.EventName, got '" + ambientSoundName + "'");
        }

        return "event:/AmbSound/" + parts[0] + "/" + parts[2];
    }
}
#endif