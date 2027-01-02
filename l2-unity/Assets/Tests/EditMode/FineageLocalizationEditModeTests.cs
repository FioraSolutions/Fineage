using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class FineageLocalizationEditModeTests
{
    const string PrefKey = "opt.locale";

    string _savedLocale;

    [SetUp]
    public void SetUp()
    {
        _savedLocale = PlayerPrefs.GetString(PrefKey, PlayerLocale.Default);
        PlayerPrefs.DeleteKey(PrefKey);
        PlayerLanguage.LoadSavedForRuntime();
        ResetCatalogs();
        FineageLocalization.EnsureLoaded();
    }

    [TearDown]
    public void TearDown()
    {
        PlayerPrefs.SetString(PrefKey, _savedLocale);
        PlayerPrefs.Save();
        PlayerLanguage.LoadSavedForRuntime();
        ResetCatalogs();
    }

    static void ResetCatalogs()
    {
        typeof(FineageLocalization)
            .GetField("_uiCatalog", BindingFlags.Static | BindingFlags.NonPublic)
            ?.SetValue(null, null);
        typeof(FineageLocalization)
            .GetField("_gameCatalog", BindingFlags.Static | BindingFlags.NonPublic)
            ?.SetValue(null, null);
        typeof(L10n)
            .GetField("_catalog", BindingFlags.Static | BindingFlags.NonPublic)
            ?.SetValue(null, null);
    }

    [Test]
    public void Default_language_is_english()
    {
        Assert.AreEqual("en", PlayerLanguage.Tag);
        Assert.AreEqual("Log In", FineageLocalization.Get("ui.login.log_in"));
    }

    [Test]
    public void Switching_to_russian_returns_russian_ui_rows()
    {
        PlayerLanguage.SetTag("ru");
        Assert.AreEqual("Вход", FineageLocalization.Get("ui.login.log_in"));
        Assert.AreEqual("Русский", FineageLocalization.DisplayLanguageName("ru"));
    }

    [Test]
    public void LanguageChanged_fires_on_switch()
    {
        int hits = 0;
        void Handler() => hits++;
        FineageLocalization.LanguageChanged += Handler;
        try
        {
            PlayerLanguage.SetTag("ru");
            Assert.AreEqual(1, hits);
            PlayerLanguage.SetTag("en");
            Assert.AreEqual(2, hits);
        }
        finally
        {
            FineageLocalization.LanguageChanged -= Handler;
        }
    }

    [Test]
    public void Persistence_round_trips_locale_tag()
    {
        PlayerLanguage.SetTag("ru");
        PlayerPrefs.Save();
        PlayerLanguage.LoadSavedForRuntime();
        Assert.AreEqual("ru", PlayerLanguage.Tag);
        PlayerLanguage.SetTag("en");
    }

    [Test]
    public void Ui_en_and_ui_ru_have_matching_non_empty_keys()
    {
        string enPath = Path.Combine(
            Application.dataPath,
            "Resources/Data/Localization/ui-en.json");
        string ruPath = Path.Combine(
            Application.dataPath,
            "Resources/Data/Localization/ui-ru.json");
        var english = L10nStringsJson.Parse(File.ReadAllText(enPath));
        var russian = L10nStringsJson.Parse(File.ReadAllText(ruPath));

        Assert.AreEqual(english.Count, russian.Count, "Key count mismatch between ui-en and ui-ru");
        foreach (var pair in english)
        {
            Assert.IsTrue(russian.ContainsKey(pair.Key), "ui-ru missing key " + pair.Key);
            Assert.IsFalse(string.IsNullOrWhiteSpace(english[pair.Key]), "ui-en empty value for " + pair.Key);
            Assert.IsFalse(string.IsNullOrWhiteSpace(russian[pair.Key]), "ui-ru empty value for " + pair.Key);
        }

        foreach (string orphan in russian.Keys)
            Assert.IsTrue(english.ContainsKey(orphan), "ui-ru orphan key " + orphan);
    }

    [Test]
    public void Ui_catalog_loads_from_resources()
    {
        var catalog = UiTextCatalog.LoadFromResources();
        Assert.IsTrue(catalog.ContainsKey("ui.login.log_in"));
        Assert.AreEqual("Log In", catalog.Get("ui.login.log_in", "en"));
    }
}