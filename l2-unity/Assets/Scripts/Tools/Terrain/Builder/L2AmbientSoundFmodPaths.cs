#if UNITY_EDITOR
using System;

/// <summary>Maps UE AmbientSound property tokens to FMOD Studio event paths (no RuntimeManager).</summary>
public static class L2AmbientSoundFmodPaths
{
    /// <summary>
    /// UE t3d tokens are <c>AmbSound.&lt;group&gt;.&lt;event&gt;</c> (see committed
    /// <c>Meta/*.t3d</c>, e.g. <c>AmbSound.Animal_Night.an_wolf_01</c>) →
    /// <c>event:/AmbSound/Animal_Night/an_wolf_01</c>.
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

        return "event:/AmbSound/" + parts[1] + "/" + parts[2];
    }
}
#endif