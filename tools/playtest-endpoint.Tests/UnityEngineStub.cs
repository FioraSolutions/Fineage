namespace UnityEngine;

/// <summary>
/// Stand-in so shared Fineage.Networking types compile in the playtest endpoint test host.
/// </summary>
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

public static class Resources
{
    public static T Load<T>(string path) where T : Object => null;
}

public class Object
{
}

public class TextAsset : Object
{
    public string text => string.Empty;
}