namespace UnityEngine;

/// <summary>
/// Stand-in so engine-free client networking helpers compile in the tools test host.
/// </summary>
public static class PlayerPrefs
{
    public static int GetInt(string key, int defaultValue) => defaultValue;

    public static void SetInt(string key, int value)
    {
    }

    public static void Save()
    {
    }
}

public static class Debug
{
    public static void LogError(object message)
    {
    }

    public static void LogWarning(object message)
    {
    }
}

public static class Application
{
    public static string persistentDataPath => "/tmp";
    public static string dataPath => "/tmp";
    public static string streamingAssetsPath => "/tmp";
}

public class Object
{
}

public static class Resources
{
    public static T Load<T>(string path) where T : Object => null;
}

public class TextAsset : Object
{
    public string text => string.Empty;
}
