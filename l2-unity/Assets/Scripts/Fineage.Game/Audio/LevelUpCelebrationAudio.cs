using UnityEngine;

/// <summary>Interlude <c>SkillSound.levelup</c> — 250 UU inner radius, table vol 40 (#2971 / skillsoundgrp).</summary>
public static class LevelUpCelebrationAudio
{
    public const float LevelUpSoundRadiusUu = 250f;
    public const float LevelUpTableVolume = 40f;
    const float InterludeVolumeMax = 255f;
    const string ResourcesPath = "Data/Sounds/SkillSound/levelup";

    public static bool TryPlay(Vector3 worldPosition, bool isLocalHero)
    {
        AudioClip clip = InterludeSfx.Load(ResourcesPath);
        if (clip == null)
        {
            Debug.LogError("[LevelUpCelebration] missing clip " + ResourcesPath);
            return false;
        }

        float volume = Mathf.Clamp01(LevelUpTableVolume / InterludeVolumeMax);

        if (isLocalHero)
        {
            InterludeSfx.Play(clip, volume);
            return true;
        }

        if (!WorldHearRangeGate.IsWithinHearRange(worldPosition))
            return false;

        InterludeSfx.PlayAt(clip, worldPosition, volume, listener: false, innerRadiusUu: LevelUpSoundRadiusUu);
        return true;
    }
}