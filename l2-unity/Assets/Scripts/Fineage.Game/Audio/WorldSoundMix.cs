using System;
using System.Collections.Generic;

/// <summary>
/// [agent 1] The one world-sound policy. Every sound that has a place in the world goes through it: creature
/// idle/social/attack voices and item waves (one-shots through <c>AudioService.PlayClipAt</c>), the looping
/// environment (official AmbientSoundObject rows: nature, crickets, birds, waves), fire and water emitters.
///
/// Audibility is the UE2 PlaySound / SoundRadius rule in <see cref="Ue2SoundAudibility"/> (UDN Sound Reference v2226):
/// full volume inside the authored Radius, <c>1 / (1 + Rolloff (d - r) / r)</c> outside, inaudible at 100 r. The mix on
/// top of it is the l2.ini [ALAudio.ALAudioSubsystem] of the Interlude client (Channels=32, Rolloff=0.5,
/// AmbientVolume=1.0, SoundVolume=1.0):
///  * Voices compete by UE2 priority, <c>volume * attenuation</c>, not by distance alone: a far loud emitter does not
///    beat a near quiet one, and a crowd of far gremlins does not push the near one out.
///  * The looping environment is ambient: it is scaled by the Ambient setting and the Ambient bus exactly like the FMOD
///    ambient events on <c>bus:/Ambient</c>. Unity-side loops were created at their raw authored volume, bypassing
///    both (fire, water and nature were 2.2x louder than the same sounds through the bus, and ignored the slider).
/// </summary>
public static class WorldSoundMix
{
    /// <summary>l2.ini [ALAudio.ALAudioSubsystem] Channels=32: voices UE2 mixes at once, all kinds together.</summary>
    public const int Channels = 32;

    /// <summary>Gain of <c>bus:/Ambient</c> in <c>AudioService.ApplyBusVolumes</c>; Unity-side ambient loops use the same.</summary>
    public const float AmbientBusScale = 0.45f;

    public const string ReasonAudible = "audible";
    public const string ReasonInaudible = "inaudible";
    public const string ReasonMissingRadius = "missing-radius";

    public readonly struct Decision
    {
        public Decision(bool audible, float attenuation, float priority, string reason)
        {
            Audible = audible;
            Attenuation = attenuation;
            Priority = priority;
            Reason = reason;
        }

        public bool Audible { get; }

        /// <summary>UE2 distance gain in 0..1.</summary>
        public float Attenuation { get; }

        /// <summary><c>volume * attenuation</c>: UE2 voice priority.</summary>
        public float Priority { get; }

        public string Reason { get; }
    }

    /// <summary>
    /// One sound heard from <paramref name="distanceMeters"/> with the authored inner <paramref name="radiusUu"/> and
    /// <paramref name="volumeScale"/> (authored volume as 0..1). A missing radius is its own reason, never a silent
    /// default.
    /// </summary>
    public static Decision Evaluate(float distanceMeters, float radiusUu, float volumeScale)
    {
        if (!Ue2SoundAudibility.HasRadius(radiusUu))
            return new Decision(false, 0f, 0f, ReasonMissingRadius);
        if (!Ue2SoundAudibility.IsAudible(distanceMeters, radiusUu))
            return new Decision(false, 0f, 0f, ReasonInaudible);
        float attenuation = Ue2SoundAudibility.Attenuation(distanceMeters, radiusUu);
        return new Decision(true, attenuation, volumeScale * attenuation, ReasonAudible);
    }

    /// <summary>
    /// Volume of a Unity-side ambient loop before Unity's own rolloff curve: authored volume, the Ambient setting
    /// (<paramref name="userAmbientScale"/> = GameSettings.Ambient x inspector ambient) and the Ambient bus.
    /// </summary>
    public static float AmbientLoopVolume(float authoredVolumeScale, float userAmbientScale) =>
        authoredVolumeScale * userAmbientScale * AmbientBusScale;

    /// <summary>
    /// Keeps the <paramref name="max"/> highest-priority candidates (ties keep the earlier one) and drops the rest.
    /// The list is reordered, highest priority first.
    /// </summary>
    public static void KeepLoudest<T>(List<T> candidates, Func<T, float> priority, int max)
    {
        if (candidates == null)
            throw new ArgumentNullException(nameof(candidates));
        if (priority == null)
            throw new ArgumentNullException(nameof(priority));
        if (max < 0)
            throw new ArgumentOutOfRangeException(nameof(max), max, "A voice budget cannot be negative.");
        if (candidates.Count <= max)
            return;

        var keyed = new List<KeyValuePair<float, int>>(candidates.Count);
        for (int i = 0; i < candidates.Count; i++)
            keyed.Add(new KeyValuePair<float, int>(priority(candidates[i]), i));
        keyed.Sort((a, b) =>
        {
            int byPriority = b.Key.CompareTo(a.Key);
            return byPriority != 0 ? byPriority : a.Value.CompareTo(b.Value);
        });

        var kept = new List<T>(max);
        for (int i = 0; i < max; i++)
            kept.Add(candidates[keyed[i].Value]);
        candidates.Clear();
        candidates.AddRange(kept);
    }
}
