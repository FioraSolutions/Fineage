using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Packet- and zone-driven clip channels (tutorial voice, quest <c>PlaySound</c>, cast SFX on dedicated buses)
/// tied to the net session host. Torn down from <see cref="NetSession"/> <c>OnDestroy</c> — the path restart,
/// return to character select, and zone disconnect all take by destroying the session object.
/// </summary>
public static class ZoneSessionAudio
{
    static readonly HashSet<AudioSource> ClipChannels = new HashSet<AudioSource>();

    public static void RegisterClipChannel(AudioSource source)
    {
        if (source == null)
            throw new System.ArgumentNullException(nameof(source));
        ClipChannels.Add(source);
    }

    /// <summary>
    /// End of an in-world session (<c>NetSession.OnDestroy</c>). Stops every registered Interlude clip channel
    /// and the cast/voice buses wired through <see cref="InterludeSfx"/>.
    /// </summary>
    public static void EndSession()
    {
        foreach (AudioSource source in ClipChannels)
        {
            if (source != null && source.isPlaying)
                source.Stop();
        }

        InterludeSfx.StopCast();
        InterludeSfx.StopVoice();
    }
}