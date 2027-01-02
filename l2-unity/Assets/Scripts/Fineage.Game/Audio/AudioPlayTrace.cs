using System;
using System.Globalization;

/// <summary>
/// One line per world/UI/music play, refusal, or voice steal.
/// On when FINEAGE_AUDIO_TRACE=1 or <see cref="FineageLog.AudioTraceEnabled"/>.
/// </summary>
public static class AudioPlayTrace
{
    public static bool? EnabledOverride;

    public static bool IsEnabled
    {
        get
        {
            if (EnabledOverride.HasValue)
                return EnabledOverride.Value;
            if (FineageLog.AudioTraceEnabled)
                return true;
            string env = Environment.GetEnvironmentVariable("FINEAGE_AUDIO_TRACE");
            return env == "1" || string.Equals(env, "true", StringComparison.OrdinalIgnoreCase);
        }
    }

    public static void Write(
        string action,
        float timeSeconds,
        string clipId,
        string source,
        string ownerName,
        int ownerId,
        float distanceMeters,
        float radiusUu,
        float volume,
        int voiceSlot,
        string reason,
        AudioCategory category = AudioCategory.Sfx,
        float appliedGain = float.NaN)
    {
        if (!IsEnabled)
            return;
        FineageLog.Info(FineageLogCategory.Audio, Format(
            action, timeSeconds, clipId, source, ownerName, ownerId,
            distanceMeters, radiusUu, volume, voiceSlot, reason, category, appliedGain));
    }

    public static string Format(
        string action,
        float timeSeconds,
        string clipId,
        string source,
        string ownerName,
        int ownerId,
        float distanceMeters,
        float radiusUu,
        float volume,
        int voiceSlot,
        string reason,
        AudioCategory category = AudioCategory.Sfx,
        float appliedGain = float.NaN)
    {
        CultureInfo c = CultureInfo.InvariantCulture;
        string line = (action ?? "play")
            + " t=" + timeSeconds.ToString("0.000", c)
            + " clip=\"" + (clipId ?? "") + "\""
            + " source=" + (string.IsNullOrEmpty(source) ? "AudioService" : source)
            + " owner=\"" + (ownerName ?? "") + "\""
            + " id=" + ownerId.ToString(c)
            + " dist=" + distanceMeters.ToString("0.00", c)
            + " radiusUu=" + radiusUu.ToString("0.###", c)
            + " cat=" + category
            + " vol=" + volume.ToString("0.00", c);
        if (!float.IsNaN(appliedGain) && !float.IsInfinity(appliedGain))
            line += " gain=" + appliedGain.ToString("0.00", c);
        if (Ue2SoundAudibility.HasRadius(radiusUu))
        {
            line += " innerM=" + Ue2SoundAudibility.InnerRadiusMeters(radiusUu).ToString("0.###", c)
                    + " outerM=" + Ue2SoundAudibility.OuterRadiusMeters(radiusUu).ToString("0.###", c);
        }

        return line
               + " slot=" + voiceSlot.ToString(c)
               + " reason=" + (reason ?? "");
    }

    public static void ClearForTests() => EnabledOverride = null;
}