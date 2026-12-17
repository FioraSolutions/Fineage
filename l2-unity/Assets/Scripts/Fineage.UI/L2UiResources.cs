using UnityEngine;

/// <summary>Resources loads for UI chrome — logs a concrete error when art is missing (no silent fallbacks).</summary>
public static class L2UiResources
{
    const string LegacyAssetsSegment = "Data/UI/Assets/";

    /// <summary>
    /// Interlude imports landed under both <c>Data/UI/Frame</c> and duplicate <c>Data/UI/Assets/Frame</c>.
    /// Layout paths are normalized to the canonical tree.
    /// </summary>
    public static string CanonicalResourcesPath(string resourcesPath)
    {
        if (string.IsNullOrEmpty(resourcesPath))
            return resourcesPath;
        if (resourcesPath.StartsWith(LegacyAssetsSegment, System.StringComparison.Ordinal))
            return "Data/UI/" + resourcesPath.Substring(LegacyAssetsSegment.Length);
        return resourcesPath;
    }

    public static Texture2D LoadTexture(string resourcesPath)
    {
        if (string.IsNullOrEmpty(resourcesPath))
        {
            Debug.LogError("[L2Ui] LoadTexture called with an empty Resources path.");
            return null;
        }

        string path = CanonicalResourcesPath(resourcesPath);
        Texture2D texture = Resources.Load<Texture2D>(path);
        if (texture == null)
            Debug.LogError("[L2Ui] Missing texture at Resources/" + path + " (layout path '" + resourcesPath + "')");
        return texture;
    }
}