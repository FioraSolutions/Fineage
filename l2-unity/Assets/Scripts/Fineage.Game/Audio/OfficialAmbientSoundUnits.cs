using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Official AmbientSoundObject property units (retail Interlude Engine.u/AmbientSoundObject.uc).
/// Hear distance is <see cref="Ue2SoundAudibility.OuterRadiusMeters"/>:
/// authored SoundRadius times 100, then L2 UU to meters.
/// </summary>
public static class OfficialAmbientSoundUnits
{
    /// <summary>Retail AmbientSoundObject.uc defaultproperties SoundPitch=64 (byte; 64 = 1.0x).</summary>
    public const float DefaultSoundPitchByte = 64f;

    /// <summary>Retail AmbientSoundObject.uc defaultproperties SoundVolume=190 (byte; 0..255).</summary>
    public const float DefaultSoundVolumeByte = 190f;

    /// <summary>Retail AmbientSoundObject.uc defaultproperties SoundRadius=64.0 (UE2 inner radius).</summary>
    public const float DefaultSoundRadiusUu = 64f;

    /// <summary>
    /// Gap after a random AmbientSound one-shot before the next play attempt, matching baked
    /// <c>AmbientSoundEmitter</c> / Interlude FMOD ambient pacing (not UE clip length alone).
    /// </summary>
    public const float RandomRetriggerDelaySeconds = 3f;

    /// <summary>Matches baked emitter clip wait (<c>clipLength * 0.99f</c>) before retrigger delay.</summary>
    public const float OneShotClipLengthMargin = 0.99f;

    /// <summary>Authored AmbientRandom 0 = continuous looped wave; &gt;0 = sporadic one-shots.</summary>
    public static bool IsContinuousClipLoop(int ambientRandom) => ambientRandom == 0;

    /// <summary>Seconds between random ambient one-shot attempts (clip play time + retrigger delay).</summary>
    public static float ComputeRandomOneShotCycleSeconds(float clipLengthSeconds)
    {
        if (clipLengthSeconds <= 0.01f)
            return 0f;
        return clipLengthSeconds * OneShotClipLengthMargin + RandomRetriggerDelaySeconds;
    }

    /// <summary>Retail AmbientRandom percent (1..100); 0 and below only arise on continuous loops.</summary>
    public static bool RollAmbientChance(int ambientRandom)
    {
        if (ambientRandom <= 0)
            return true;
        return UnityEngine.Random.Range(1, 101) <= ambientRandom;
    }

    /// <summary>Outer cutoff of an authored SoundRadius, in Unity meters.</summary>
    public static float RadiusToUnity(float officialRadiusUu) =>
        Ue2SoundAudibility.OuterRadiusMeters(officialRadiusUu);

    /// <summary>Resolves omitted (0) AmbientSoundObject.SoundRadius to retail default 64 UU.</summary>
    public static float ResolveSoundRadiusUu(float authoredUu) =>
        Ue2SoundAudibility.HasRadius(authoredUu) ? authoredUu : DefaultSoundRadiusUu;

    /// <summary>
    /// Retail UE2 byte SoundPitch (default 64 = 1.0x). Omitted values are stored as 0 in the TSV
    /// and map to 1.0x; authored values scale linearly as SoundPitch / 64.
    /// </summary>
    public static float PitchToMultiplier(float officialPitch)
    {
        if (officialPitch <= 0f)
            return 1f;
        return Mathf.Clamp(officialPitch / DefaultSoundPitchByte, 0.05f, 4f);
    }

    /// <summary>
    /// Retail UE2 byte SoundVolume (0..255, default 190). Omitted values are stored as 0 in the TSV
    /// and map to 190 / 255.
    /// </summary>
    public static float VolumeToScale(float officialVolume)
    {
        if (officialVolume <= 0f)
            return DefaultSoundVolumeByte / 255f;
        return Mathf.Clamp01(officialVolume / 255f);
    }

    /// <summary>
    /// Retail AmbientSoundObject.ASType1 gating: AST1_Day/AST1_Night follow WorldClock,
    /// AST1_Water plays only while the listener is underwater (never on dry land in towns).
    /// </summary>
    public static bool IsTypeActive(AmbientSoundType type, bool isNight, bool isUnderwater)
    {
        if (type == AmbientSoundType.AST1_Always || type == AmbientSoundType.AST1_RangeTime)
            return true;
        if (type == AmbientSoundType.AST1_Day)
            return !isNight;
        if (type == AmbientSoundType.AST1_Night)
            return isNight;
        if (type == AmbientSoundType.AST1_Water)
            return isUnderwater;
        return true;
    }

    /// <summary>
    /// Builds the deduplicated list of map names to scan around (tileX, tileY) plus activeSceneName,
    /// avoiding double-counting when the active scene name is already in the surrounding tile grid.
    /// </summary>
    public static void CollectUniqueMaps(
        int tileX,
        int tileY,
        int tileReach,
        string activeSceneName,
        List<string> output,
        HashSet<string> seen)
    {
        output.Clear();
        seen.Clear();
        for (int dx = -tileReach; dx <= tileReach; dx++)
        {
            for (int dy = -tileReach; dy <= tileReach; dy++)
            {
                string map = VectorUtils.FormatSwMapName(tileX + dx, tileY + dy);
                if (seen.Add(map))
                    output.Add(map);
            }
        }

        if (!string.IsNullOrEmpty(activeSceneName) && seen.Add(activeSceneName))
            output.Add(activeSceneName);
    }

    public static bool TryParseType(string value, out AmbientSoundType type)
    {
        type = AmbientSoundType.AST1_Always;
        if (string.IsNullOrEmpty(value))
            return true;
        if (value == "0" || value == "AST1_Always")
        {
            type = AmbientSoundType.AST1_Always;
            return true;
        }
        if (value == "1" || value == "AST1_Day")
        {
            type = AmbientSoundType.AST1_Day;
            return true;
        }
        if (value == "2" || value == "AST1_Night")
        {
            type = AmbientSoundType.AST1_Night;
            return true;
        }
        if (value == "3" || value == "AST1_Water")
        {
            type = AmbientSoundType.AST1_Water;
            return true;
        }
        if (value == "4" || value == "AST1_RangeTime")
        {
            type = AmbientSoundType.AST1_RangeTime;
            return true;
        }
        return Enum.TryParse(value, out type);
    }
}
