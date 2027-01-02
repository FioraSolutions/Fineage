using System;
using UnityEngine;

/// <summary>Client UI localization entry point: catalog lookup, persistence, and live rebind.</summary>
public static class FineageLocalization
{
    static UiTextCatalog _uiCatalog;
    static LocalizationCatalog _gameCatalog;

    public static event Action LanguageChanged;

    public static string[] AvailableLanguages { get; private set; } = { PlayerLocale.Default, "ru" };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        PlayerLanguage.LoadSavedForRuntime();
        EnsureLoaded();
    }

    public static void EnsureLoaded()
    {
        if (_uiCatalog == null)
            _uiCatalog = UiTextCatalog.LoadFromResources();
        if (_gameCatalog == null)
        {
            _gameCatalog = LocalizationCatalog.LoadFromResources(UnityLocalizationLog.Instance);
            L10nRuntime.Catalog = _gameCatalog;
        }

        L10nRuntime.Tag = PlayerLanguage.Tag;
    }

    static UiTextCatalog Ui => _uiCatalog ??= UiTextCatalog.LoadFromResources();

    static LocalizationCatalog Game => _gameCatalog ??= LocalizationCatalog.LoadFromResources(UnityLocalizationLog.Instance);

    public static string CurrentLanguage => PlayerLanguage.Tag;

    public static string Get(string key)
    {
        EnsureLoaded();
        L10nRuntime.Tag = PlayerLanguage.Tag;
        if (Ui.ContainsKey(key))
            return Ui.Get(key, PlayerLanguage.Tag);
        return Game.Get(key, PlayerLanguage.Tag);
    }

    public static string Format(string key, params object[] args)
    {
        EnsureLoaded();
        if (Ui.ContainsKey(key))
            return Ui.Format(key, PlayerLanguage.Tag, args);
        return Game.Format(key, PlayerLanguage.Tag, args);
    }

    public static string Resolve(string key, string englishFallback)
    {
        EnsureLoaded();
        if (Ui.ContainsKey(key))
            return Ui.Get(key, PlayerLanguage.Tag);
        return Game.Resolve(key, PlayerLanguage.Tag, englishFallback);
    }

    public static void SetLanguage(string localeTag)
    {
        PlayerLanguage.SetTag(localeTag);
    }

    internal static void NotifyLanguageChanged()
    {
        LanguageChanged?.Invoke();
        L10n.NotifyLocaleChanged();
    }

    public static string DisplayLanguageName(string tag)
    {
        if (tag == "en")
            return Get("ui.language.english");
        if (tag == "ru")
            return Get("ui.language.russian");
        return tag;
    }

    public static string[] DisplayLanguageNames()
    {
        string[] tags = AvailableLanguages;
        var labels = new string[tags.Length];
        for (int i = 0; i < tags.Length; i++)
            labels[i] = DisplayLanguageName(tags[i]);
        return labels;
    }
}