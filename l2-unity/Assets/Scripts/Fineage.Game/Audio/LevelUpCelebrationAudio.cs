using UnityEngine;

/// <summary>Interlude <c>SkillSound.levelup</c> — 250 UU inner radius, table vol 40 (#2971 / skillsoundgrp).</summary>
public static class LevelUpCelebrationAudio
{
    public const float LevelUpSoundRadiusUu = 250f;
    public const float LevelUpTableVolume = 40f;
    const float InterludeVolumeMax = 255f;
    const string ResourcesPath = "Data/Sounds/SkillSound/levelup";

    public static bool TryPlay(Entity entity, bool isLocalHero)
    {
        if (entity == null || entity.transform == null)
            return false;

        AudioClip clip = InterludeSfx.Load(ResourcesPath);
        if (clip == null)
        {
            Debug.LogError("[LevelUpCelebration] missing clip " + ResourcesPath);
            return false;
        }

        float volume = Mathf.Clamp01(LevelUpTableVolume / InterludeVolumeMax);
        Vector3 pos = entity.transform.position;
        int casterId = entity.Identity != null ? entity.Identity.Id : 0;

        if (isLocalHero)
        {
            InterludeSfx.PlayCast(casterId, pos, isHero: true, clip, volume);
            return true;
        }

        if (!AudioWorldGate.IsWithinHearRange(pos))
            return false;

        InterludeSfx.PlayAt(clip, pos, volume, listener: false, innerRadiusUu: LevelUpSoundRadiusUu);
        return true;
    }
}