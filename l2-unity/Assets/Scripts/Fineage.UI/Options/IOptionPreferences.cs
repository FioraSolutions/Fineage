using System.Collections.Generic;

/// <summary>
/// Preferences backend for OptionWnd-only keys (opt.optionwnd.*).
/// Tests inject an in-memory store so they never write the developer's PlayerPrefs.
/// </summary>
public interface IOptionPreferences
{
    int GetInt(string key, int fallback);
    void SetInt(string key, int value);
    void Save();
}

public sealed class PlayerPrefsOptionPreferences : IOptionPreferences
{
    public int GetInt(string key, int fallback) => UnityEngine.PlayerPrefs.GetInt(key, fallback);

    public void SetInt(string key, int value) => UnityEngine.PlayerPrefs.SetInt(key, value);

    public void Save() => UnityEngine.PlayerPrefs.Save();
}

public sealed class MemoryOptionPreferences : IOptionPreferences
{
    readonly Dictionary<string, int> _values = new Dictionary<string, int>();

    public int GetInt(string key, int fallback)
    {
        int value;
        return _values.TryGetValue(key, out value) ? value : fallback;
    }

    public void SetInt(string key, int value)
    {
        _values[key] = value;
    }

    public void Save()
    {
    }
}
