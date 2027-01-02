using UnityEngine;

/// <summary>Account UI language, persisted locally and sent on Auth / EnterWorld.</summary>
public static class PlayerLanguage
{
    const string PrefKey = "opt.locale";

    public static string Tag { get; private set; } = PlayerLocale.Default;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void LoadSaved() => LoadSavedForRuntime();

    public static string ResolveSystemDefault(SystemLanguage language) =>
        language == SystemLanguage.Russian ? "ru" : PlayerLocale.Default;

    internal static void LoadSavedForRuntime()
    {
        string raw = PlayerPrefs.HasKey(PrefKey)
            ? PlayerPrefs.GetString(PrefKey, PlayerLocale.Default)
            : ResolveSystemDefault(Application.systemLanguage);
        Tag = PlayerLocale.Normalize(raw);
        L10nRuntime.Tag = Tag;
    }

    public static void SetTag(string raw)
    {
        string next = PlayerLocale.Normalize(raw);
        if (Tag == next)
            return;
        Tag = next;
        L10nRuntime.Tag = Tag;
        PlayerPrefs.SetString(PrefKey, Tag);
        PlayerPrefs.Save();
        FineageLocalization.NotifyLanguageChanged();
    }

    public static string[] AvailableTags => FineageLocalization.AvailableLanguages;
}