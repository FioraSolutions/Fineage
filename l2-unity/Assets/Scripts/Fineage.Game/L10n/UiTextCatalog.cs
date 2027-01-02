using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// UI string table loaded from <c>Resources/Data/Localization/ui-&lt;locale&gt;.json</c>.
/// English is authoritative; other locales fall back with a warning when a row is missing.
/// </summary>
public sealed class UiTextCatalog
{
    public const string EnglishResourcePath = "Data/Localization/ui-en";
    public const string RussianResourcePath = "Data/Localization/ui-ru";

    readonly Dictionary<string, Dictionary<string, string>> _tables;
    readonly HashSet<string> _registeredKeys;

    UiTextCatalog(
        Dictionary<string, Dictionary<string, string>> tables,
        HashSet<string> registeredKeys)
    {
        _tables = tables;
        _registeredKeys = registeredKeys;
    }

    public static UiTextCatalog LoadFromResources()
    {
        var tables = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        TextAsset english = Resources.Load<TextAsset>(EnglishResourcePath);
        if (english == null)
        {
            Debug.LogError(
                "event=l10n_missing key=ui-table locale=" + PlayerLocale.Default
                + " path=" + EnglishResourcePath);
            tables[PlayerLocale.Default] = new Dictionary<string, string>(StringComparer.Ordinal);
        }
        else
        {
            tables[PlayerLocale.Default] = ParseTable(english.text, PlayerLocale.Default);
        }

        TextAsset russian = Resources.Load<TextAsset>(RussianResourcePath);
        if (russian == null)
        {
            Debug.LogError("event=l10n_missing key=ui-table locale=ru path=" + RussianResourcePath);
            tables["ru"] = new Dictionary<string, string>(StringComparer.Ordinal);
        }
        else
        {
            tables["ru"] = ParseTable(russian.text, "ru");
        }

        var registered = new HashSet<string>(_tablesKeySet(tables, PlayerLocale.Default), StringComparer.Ordinal);
        return new UiTextCatalog(tables, registered);
    }

    static HashSet<string> _tablesKeySet(Dictionary<string, Dictionary<string, string>> tables, string locale)
    {
        if (tables.TryGetValue(locale, out Dictionary<string, string> table) && table != null)
            return new HashSet<string>(table.Keys, StringComparer.Ordinal);
        return new HashSet<string>(StringComparer.Ordinal);
    }

    static Dictionary<string, string> ParseTable(string json, string locale)
    {
        try
        {
            return L10nStringsJson.Parse(json);
        }
        catch (Exception ex)
        {
            Debug.LogError("event=l10n_parse_error locale=" + locale + " error=" + ex.Message);
            return new Dictionary<string, string>(StringComparer.Ordinal);
        }
    }

    public IReadOnlyCollection<string> RegisteredKeys => _registeredKeys;

    public bool ContainsKey(string key) =>
        !string.IsNullOrEmpty(key) && _registeredKeys.Contains(key);

    public string Get(string key, string locale)
    {
        if (string.IsNullOrEmpty(key))
            return "";

        string tag = PlayerLocale.Normalize(locale);
        if (TryExact(tag, key, out string hit))
            return hit;

        if (!PlayerLocale.IsDefault(tag))
        {
            Debug.LogWarning(
                "event=l10n_fallback key=" + key + " locale=" + tag + " fallback=" + PlayerLocale.Default);
            if (TryExact(PlayerLocale.Default, key, out string english))
                return english;
        }

        if (_registeredKeys.Contains(key))
        {
            Debug.LogError(
                "event=l10n_missing key=" + key + " locale=" + PlayerLocale.Default);
            return key;
        }

        return key;
    }

    bool TryExact(string locale, string key, out string value)
    {
        value = "";
        if (!_tables.TryGetValue(locale, out Dictionary<string, string> table))
            return false;
        return table.TryGetValue(key, out value);
    }

    public string Format(string key, string locale, params object[] args)
    {
        string template = Get(key, locale);
        if (args == null || args.Length == 0)
            return template;
        return string.Format(System.Globalization.CultureInfo.InvariantCulture, template, args);
    }
}