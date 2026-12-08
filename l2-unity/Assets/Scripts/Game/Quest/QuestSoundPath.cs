using System;

/// <summary>
/// Wire sound name of the zone PlaySound packet -> Resources clip path.
/// Datapack tokens (<c>ItemSound.quest_finish</c>) go through the shared <see cref="InterludeSoundTokenPath"/> (token -> FMOD event -> Resources path);
/// no second path builder. Anything unresolvable is reported with the wire name, never replaced by a default.
/// </summary>
public static class QuestSoundPath
{
    /// <summary>
    /// Interlude voice package language suffix on disk (e.g. <c>tutorial_voice_001a-e.ogg</c>);
    /// Mobius wire names omit it (<c>tutorial_voice_001a</c>).
    /// </summary>
    public const string TutorialVoiceLanguageSuffix = "-e";

    public const string TutorialVoicePrefix = "tutorial_voice";
    public const string VoiceRoot = "Data/Sounds/Voice/";
    public const int MusicType = 1;

    public static bool TryResolve(string file, int type, out string resourcesPath, out bool isVoice, out string error)
    {
        resourcesPath = null;
        isVoice = false;
        error = null;

        string stem = (file ?? "").Trim();
        if (stem.Length == 0)
        {
            error = "empty file name.";
            return false;
        }

        if (type == MusicType)
        {
            resourcesPath = AudioPathResolver.ResourcesMusicRoot + stem;
            return true;
        }

        if (stem.StartsWith(TutorialVoicePrefix, StringComparison.OrdinalIgnoreCase))
        {
            isVoice = true;
            resourcesPath = VoiceRoot + stem + TutorialVoiceLanguageSuffix;
            return true;
        }

        if (!InterludeSoundTokenPath.TryFromDatToken(stem, out string fmodEvent))
        {
            error = $"wire name '{stem}' is not a known Interlude sound token (expected ItemSound.*/MonSound.*/SkillSound.* or tutorial_voice*).";
            return false;
        }

        resourcesPath = InterludeSoundTokenPath.ResourcesPathFromFmodEvent(fmodEvent);
        if (resourcesPath == null)
        {
            error = $"no Resources path for wire name '{stem}' (fmod event {fmodEvent}).";
            return false;
        }

        return true;
    }
}
