using UnityEngine;

public static partial class InterludeSfx
{
    public static void PlayCast(int casterId, Vector3 worldPos, bool isHero, AudioClip clip, float volume = 0.85f) =>
        InterludeSfxBridge.PlayCastForCaster?.Invoke(casterId, worldPos, isHero, clip, volume);

    public static void StopCast(int casterId) =>
        InterludeSfxBridge.StopCastForCaster?.Invoke(casterId);

    public static void PlayCastVoice(int casterId, Vector3 worldPos, bool isHero, AudioClip clip, float volume = 1f) =>
        InterludeSfxBridge.PlayVoiceForCaster?.Invoke(casterId, worldPos, isHero, clip, volume);

    public static void StopCastVoice(int casterId) =>
        InterludeSfxBridge.StopVoiceForCaster?.Invoke(casterId);

    public static void PlayVoice2D(AudioClip clip, float volume = 1f) =>
        InterludeSfxBridge.PlayClip2D?.Invoke(clip, AudioCategory.Voice, volume);

    public static void PlayAfter(float delaySeconds, System.Action action) =>
        InterludeSfxBridge.PlayDelayed?.Invoke(delaySeconds, action);

    /// <summary>Schedules on <c>Time.time</c> (scaled game time), matching cast animation.</summary>
    public static void PlayAfterScaled(float delaySeconds, System.Action action) =>
        InterludeSfxBridge.PlayDelayedScaled?.Invoke(delaySeconds, action);
}