using System;

/// <summary>
/// Maps Interlude datapack tokens (ItemSound.foo, MonSound*.bar, ChrSound.*) to FMOD event paths.
/// </summary>
public static class InterludeSoundTokenPath
{
    public const string ItemSoundPrefix = "event:/ItemSound/";
    public const string MonSoundPrefix = "event:/MonSound/";
    public const string SkillSoundPrefix = "event:/SkillSound/";
    public const string InterfaceSoundPrefix = "event:/InterfaceSound/";

    /// <summary>
    /// True for MonSound, MonSound2, MonSound3, MonSound4, MonSound5, MonSound6, MonSound7, MonSound19, etc.
    /// </summary>
    public static bool IsMonSoundBank(string bank)
    {
        if (string.IsNullOrEmpty(bank))
            return false;
        if (!bank.StartsWith("monsound", StringComparison.OrdinalIgnoreCase))
            return false;
        for (int i = "monsound".Length; i < bank.Length; i++)
        {
            if (bank[i] < '0' || bank[i] > '9')
                return false;
        }

        return true;
    }

    public static bool TryFromDatToken(string token, out string fmodEventPath)
    {
        fmodEventPath = null;
        if (string.IsNullOrWhiteSpace(token))
            return false;

        string cleaned = DatUtils.CleanupString(token);
        if (string.IsNullOrEmpty(cleaned))
            return false;

        int dot = cleaned.IndexOf('.');
        if (dot <= 0 || dot >= cleaned.Length - 1)
            return false;

        string bank = cleaned.Substring(0, dot);
        string stem = cleaned.Substring(dot + 1);
        if (string.IsNullOrEmpty(stem))
            return false;

        if (IsMonSoundBank(bank))
        {
            fmodEventPath = MonSoundPrefix + stem;
            return true;
        }

        switch (bank.ToLowerInvariant())
        {
            case "itemsound":
                fmodEventPath = ItemSoundPrefix + stem;
                return true;
            case "skillsound":
                fmodEventPath = SkillSoundPrefix + stem;
                return true;
            case "interfacesound":
                fmodEventPath = InterfaceSoundPrefix + stem;
                return false;
            default:
                return false;
        }
    }

    public static bool IsUiOrInterfaceEvent(string fmodEventPath)
    {
        if (string.IsNullOrEmpty(fmodEventPath))
            return true;

        string lower = fmodEventPath.ToLowerInvariant();
        return lower.StartsWith(InterfaceSoundPrefix.ToLowerInvariant())
            || lower.Contains("/interface")
            || lower.Contains("/ui/");
    }

    public static bool IsCombatSfxEvent(string fmodEventPath)
    {
        if (string.IsNullOrEmpty(fmodEventPath))
            return false;
        if (IsUiOrInterfaceEvent(fmodEventPath))
            return false;

        string lower = fmodEventPath.ToLowerInvariant();
        return lower.StartsWith("event:/itemsound/")
            || lower.StartsWith("event:/monsound/")
            || lower.StartsWith("event:/skillsound/")
            || lower.StartsWith("event:/chrsound/");
    }

    public static string ResourcesPathFromFmodEvent(string fmodEventPath)
    {
        if (string.IsNullOrEmpty(fmodEventPath) || !fmodEventPath.StartsWith("event:/"))
            return null;

        string tail = fmodEventPath.Substring("event:/".Length);
        int slash = tail.IndexOf('/');
        if (slash <= 0)
            return null;

        string bank = tail.Substring(0, slash);
        string stem = tail.Substring(slash + 1);
        if (string.IsNullOrEmpty(stem))
            return null;

        if (IsMonSoundBank(bank))
            return AudioPathResolver.ResourcesMonSoundRoot + stem;

        switch (bank.ToLowerInvariant())
        {
            case "itemsound":
                return AudioPathResolver.ResourcesItemSoundRoot + stem;
            case "skillsound":
                return AudioPathResolver.ResourcesSkillClip(stem);
            default:
                return null;
        }
    }
}
