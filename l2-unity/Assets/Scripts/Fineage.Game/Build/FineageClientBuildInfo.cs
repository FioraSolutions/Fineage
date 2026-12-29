using UnityEngine;

/// <summary>
/// Single diagnostic token for playtest logs (commit stamp when present, else Unity bundle version).
/// Mac/CI builds may write <c>StreamingAssets/Data/Meta/FineageBuildStamp.txt</c> (one line: git sha or tag).
/// </summary>
public static class FineageClientBuildInfo
{
    const string StampRelativePath = "Data/Meta/FineageBuildStamp";

    static string _cached;

    public static string DiagnosticLabel
    {
        get
        {
            if (_cached != null)
                return _cached;
            string stamp = LoadStampFile();
            _cached = string.IsNullOrEmpty(stamp)
                ? "unity-" + Application.version
                : stamp;
            return _cached;
        }
    }

    /// <summary>Test seam only.</summary>
    public static void ResetForTests()
    {
        _cached = null;
    }

    static string LoadStampFile()
    {
        var asset = Resources.Load<TextAsset>(StampRelativePath);
        if (asset == null || string.IsNullOrWhiteSpace(asset.text))
            return null;
        return asset.text.Trim();
    }
}