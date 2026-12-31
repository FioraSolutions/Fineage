using UnityEngine;

public static partial class InterludeSfx
{
    public const float WorldHearMinMeters = AudioWorldConstants.HearMinMeters;
    public const float WorldHearMaxMeters = AudioWorldConstants.HearMaxMeters;

    public static bool IsCastPlaying(int casterId) =>
        InterludeSfxBridge.IsCastPlayingForCaster != null &&
        InterludeSfxBridge.IsCastPlayingForCaster(casterId);

    public static float CastRemainingSec(int casterId) =>
        InterludeSfxBridge.CastRemainingSecForCaster != null
            ? InterludeSfxBridge.CastRemainingSecForCaster(casterId)
            : 0f;

    public static bool Play(string resourcesPath, float volume = 0.85f) =>
        InterludeSfxBridge.PlayResourcesPath != null
        && InterludeSfxBridge.PlayResourcesPath(resourcesPath, volume);

    public static void Play(AudioClip clip, float volume = 0.85f) =>
        InterludeSfxBridge.PlayClip2D?.Invoke(clip, AudioCategory.Sfx, volume);

    public static void PlayAt(
        AudioClip clip,
        Vector3 worldPos,
        float volume,
        bool listener,
        float innerRadiusUu = float.NaN,
        int ownerId = 0,
        int soundSlot = Ue2SoundAudibility.SlotMisc)
    {
        if (InterludeSfxBridge.PlayClipAtRanged != null)
        {
            InterludeSfxBridge.PlayClipAtRanged(
                clip, worldPos, AudioCategory.Sfx, volume, listener, ownerId, soundSlot, innerRadiusUu);
            return;
        }

        InterludeSfxBridge.PlayClipAt?.Invoke(clip, worldPos, AudioCategory.Sfx, volume, listener, ownerId, soundSlot);
    }
}